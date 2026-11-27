// OtpService — 6-digit email OTP (generate / store / verify).
// Rules (from the notes file): crypto-random OTP, store only the SHA256 hash in the DB,
// 5 minute expiry, 5 wrong attempts = code invalid, Used = true when correct.
using System.Security.Cryptography;
using System.Text;
using FIRManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Services;

public class OtpService
{
    private readonly ApplicationDbContext _db;

    public OtpService(ApplicationDbContext db) => _db = db;

    // 6-digit OTP (100000 - 999999) — crypto-safe random
    public static string GenerateOtp()
        => RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

    // SHA256 hash of the OTP (hex) — never store the plain OTP in the DB
    public static string HashOtp(string otp)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(otp)));

    // Create a new OTP + save it in the DB. Old unused codes for the same email+purpose
    // Invalidate them (only the latest OTP is valid at a time).
    // Returns: plain OTP (only for sending the email — the hash went into the DB).
    public async Task<string> CreateOtpAsync(string email, string purpose)
    {
        string otp = GenerateOtp();

        var old = await _db.OTP_Codes
            .Where(o => o.Email == email && o.Purpose == purpose && !o.Used)
            .ToListAsync();
        foreach (var o in old) o.Used = true;

        _db.OTP_Codes.Add(new OtpCode
        {
            Email = email,
            CodeHash = HashOtp(otp),
            Purpose = purpose,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            Attempts = 0,
            Used = false,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return otp;
    }

    // Verify the OTP. On a wrong code, Attempts + 1.
    // Returns true only when: code found, not expired, not Used, attempts < 5.
    public async Task<bool> VerifyOtpAsync(string email, string purpose, string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return false;

        var otp = await _db.OTP_Codes
            .Where(o => o.Email == email && o.Purpose == purpose && !o.Used)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync();
        if (otp == null) return false;

        if (otp.ExpiresAt <= DateTime.UtcNow || otp.Attempts >= 5)
        {
            otp.Used = true;   // so an expired / locked code cannot be tried again
            await _db.SaveChangesAsync();
            return false;
        }

        if (HashOtp(code.Trim()) == otp.CodeHash)
        {
            otp.Used = true;
            await _db.SaveChangesAsync();
            return true;
        }

        otp.Attempts++;
        await _db.SaveChangesAsync();
        return false;
    }
}
