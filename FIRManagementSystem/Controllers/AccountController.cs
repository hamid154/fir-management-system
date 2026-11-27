// AccountController — Register (OTP) / Login / Logout / Forgot + Reset / Change Password.
// The OTP flow runs in the session:
//   Register: form -> user data in session (pending) -> OTP email -> Verify -> user is created
//   Reset:    email -> OTP -> Verify -> ResetPassword form (session me verified email)
// Login: PBKDF2 hash verify. If the seed admin is still using Admin@123
// then a password change is forced on first login.
using System.Security.Claims;
using FIRManagementSystem.Models;
using FIRManagementSystem.Services;
using FIRManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Controllers;

public class AccountController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly OtpService _otp;
    private readonly EmailService _email;

    private const string S_RegName = "PendingReg_Name";
    private const string S_RegEmail = "PendingReg_Email";
    private const string S_RegPhone = "PendingReg_Phone";
    private const string S_RegAddress = "PendingReg_Address";
    private const string S_RegCity = "PendingReg_City";
    private const string S_RegState = "PendingReg_State";
    private const string S_RegPIN = "PendingReg_PIN";
    private const string S_RegHash = "PendingReg_Hash";
    private const string S_RegSalt = "PendingReg_Salt";
    private const string S_OtpEmail = "OtpEmail";
    private const string S_OtpPurpose = "OtpPurpose";
    private const string S_ResetVerified = "ResetVerifiedEmail";

    public AccountController(ApplicationDbContext db, OtpService otp, EmailService email)
    {
        _db = db; _otp = otp; _email = email;
    }

    // ---------------- LOGIN ----------------
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View(new LoginVm());
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVm vm, string? returnUrl = null)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == vm.Email.Trim());
        if (user == null || !PasswordService.VerifyPassword(vm.Password, user.Salt, user.PasswordHash))
        {
            ModelState.AddModelError("", "Incorrect email or password. Please try again.");
            return View(vm);
        }

        await SignInAsync(user, vm.RememberMe);

        // Seed admin is still on the default password -> change it first
        if (user.Role == "admin" && PasswordService.IsSeededAdminPassword(user.Salt, user.PasswordHash))
        {
            TempData["Warning"] = "This is the default admin password. Please change your password first — this is required.";
            return RedirectToAction("ChangePassword");
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }

    private async Task SignInAsync(User user, bool persistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = persistent });
    }

    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login");
    }

    // ---------------- REGISTER (OTP) ----------------
    [HttpGet, AllowAnonymous]
    public IActionResult Register() => View(new RegisterVm());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        string email = vm.Email.Trim().ToLower();
        if (await _db.Users.AnyAsync(u => u.Email == email))
        {
            ModelState.AddModelError("Email", "An account with this email already exists. Please log in.");
            return View(vm);
        }

        // The user is NOT created in the DB yet — OTP verification comes first.
        // Keep pending data in the session (not the plain password, keep hash+salt).
        string salt = PasswordService.CreateSalt();
        HttpContext.Session.SetString(S_RegName, vm.Name.Trim());
        HttpContext.Session.SetString(S_RegEmail, email);
        HttpContext.Session.SetString(S_RegPhone, vm.Phone.Trim());
        HttpContext.Session.SetString(S_RegAddress, vm.Address.Trim());
        HttpContext.Session.SetString(S_RegCity, vm.City.Trim());
        HttpContext.Session.SetString(S_RegState, vm.State.Trim());
        HttpContext.Session.SetString(S_RegPIN, vm.PINCode.Trim());
        HttpContext.Session.SetString(S_RegHash, PasswordService.HashPassword(vm.Password, salt));
        HttpContext.Session.SetString(S_RegSalt, salt);
        HttpContext.Session.SetString(S_OtpEmail, email);
        HttpContext.Session.SetString(S_OtpPurpose, "register");

        string otp = await _otp.CreateOtpAsync(email, "register");
        var (sent, demoOtp) = await _email.SendOtpAsync(email, otp);
        if (sent)
            TempData["Info"] = $"OTP has been sent to {email} (expires in 5 minutes).";
        else
            TempData["DemoOtp"] = demoOtp;   // Gmail not configured — UI will show "Demo OTP"

        return RedirectToAction("VerifyOtp");
    }

    // ---------------- VERIFY OTP (register + reset) ----------------
    [HttpGet, AllowAnonymous]
    public IActionResult VerifyOtp()
    {
        string? email = HttpContext.Session.GetString(S_OtpEmail);
        if (string.IsNullOrEmpty(email)) return RedirectToAction("Login");
        return View(new VerifyOtpVm
        {
            Email = email,
            Purpose = HttpContext.Session.GetString(S_OtpPurpose) ?? "register"
        });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyOtp(VerifyOtpVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        string email = vm.Email.Trim().ToLower();
        bool ok = await _otp.VerifyOtpAsync(email, vm.Purpose, vm.Code);
        if (!ok)
        {
            ModelState.AddModelError("Code", "Incorrect or expired OTP. Please try again (after 5 wrong attempts you will need a new OTP).");
            return View(vm);
        }

        if (vm.Purpose == "reset")
        {
            HttpContext.Session.SetString(S_ResetVerified, email);
            TempData["Info"] = "OTP verified. Now set a new password.";
            return RedirectToAction("ResetPassword");
        }

        // Register purpose: create the user from pending data
        string? pendingEmail = HttpContext.Session.GetString(S_RegEmail);
        string? pendingHash = HttpContext.Session.GetString(S_RegHash);
        string? pendingSalt = HttpContext.Session.GetString(S_RegSalt);
        if (string.IsNullOrEmpty(pendingEmail) || string.IsNullOrEmpty(pendingHash)
            || string.IsNullOrEmpty(pendingSalt))
        {
            TempData["Error"] = "Registration session has expired. Please register again.";
            return RedirectToAction("Register");
        }
        var user = new User
        {
            Name = HttpContext.Session.GetString(S_RegName) ?? "",
            Email = pendingEmail,
            Phone = HttpContext.Session.GetString(S_RegPhone) ?? "",
            PasswordHash = pendingHash,
            Salt = pendingSalt,
            Role = "citizen",
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        // Citizen profile from the registration form
        _db.CitizenProfiles.Add(new CitizenProfile
        {
            UserId = user.Id,
            Address = HttpContext.Session.GetString(S_RegAddress) ?? "",
            City = HttpContext.Session.GetString(S_RegCity) ?? "",
            State = HttpContext.Session.GetString(S_RegState) ?? "",
            PINCode = HttpContext.Session.GetString(S_RegPIN) ?? "",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        HttpContext.Session.Remove(S_RegName);
        HttpContext.Session.Remove(S_RegEmail);
        HttpContext.Session.Remove(S_RegPhone);
        HttpContext.Session.Remove(S_RegAddress);
        HttpContext.Session.Remove(S_RegCity);
        HttpContext.Session.Remove(S_RegState);
        HttpContext.Session.Remove(S_RegPIN);
        HttpContext.Session.Remove(S_RegHash);
        HttpContext.Session.Remove(S_RegSalt);
        HttpContext.Session.Remove(S_OtpEmail);
        HttpContext.Session.Remove(S_OtpPurpose);

        await SignInAsync(user, false);
        TempData["Success"] = $"Welcome, {user.Name}! Your account has been created.";
        return RedirectToAction("Index", "Home");
    }

    // ---------------- FORGOT / RESET PASSWORD ----------------
    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword() => View(new ForgotPasswordVm());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        string email = vm.Email.Trim().ToLower();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        // Security: same message whether the account exists or not (so the email cannot be enumerated)
        if (user != null)
        {
            HttpContext.Session.SetString(S_OtpEmail, email);
            HttpContext.Session.SetString(S_OtpPurpose, "reset");
            string otp = await _otp.CreateOtpAsync(email, "reset");
            var (sent, demoOtp) = await _email.SendOtpAsync(email, otp);
            if (!sent) TempData["DemoOtp"] = demoOtp;
        }
        TempData["Info"] = "If an account exists for this email, an OTP has been sent.";
        return RedirectToAction("VerifyOtp");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResetPassword()
    {
        string? email = HttpContext.Session.GetString(S_ResetVerified);
        if (string.IsNullOrEmpty(email)) return RedirectToAction("ForgotPassword");
        return View(new ResetPasswordVm { Email = email });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        string? verified = HttpContext.Session.GetString(S_ResetVerified);
        if (verified == null || verified != vm.Email.Trim().ToLower())
        {
            TempData["Error"] = "Please verify the OTP first.";
            return RedirectToAction("ForgotPassword");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == vm.Email.Trim().ToLower());
        if (user == null) return RedirectToAction("Login");

        user.Salt = PasswordService.CreateSalt();
        user.PasswordHash = PasswordService.HashPassword(vm.NewPassword, user.Salt);
        await _db.SaveChangesAsync();

        HttpContext.Session.Remove(S_ResetVerified);
        HttpContext.Session.Remove(S_OtpEmail);
        HttpContext.Session.Remove(S_OtpPurpose);
        TempData["Success"] = "Password changed. Please log in with your new password.";
        return RedirectToAction("Login");
    }

    // ---------------- CHANGE PASSWORD (after login) ----------------
    [HttpGet, Authorize]
    public IActionResult ChangePassword() => View(new ChangePasswordVm());

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return RedirectToAction("Login");

        if (!PasswordService.VerifyPassword(vm.CurrentPassword, user.Salt, user.PasswordHash))
        {
            ModelState.AddModelError("CurrentPassword", "Current password is incorrect.");
            return View(vm);
        }

        user.Salt = PasswordService.CreateSalt();
        user.PasswordHash = PasswordService.HashPassword(vm.NewPassword, user.Salt);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Password changed.";
        return RedirectToAction("Index", "Home");
    }
}
