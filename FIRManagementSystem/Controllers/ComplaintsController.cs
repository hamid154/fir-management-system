// ComplaintsController — online complaints.
// A complaint is NEVER auto-converted into an FIR. A citizen files it,
// staff review it (Submitted -> Under Review), and only then an officer or
// admin registers an FIR from it (RegisterFIR). Rejected complaints stay
// rejected — no FIR is created from them.
using System.Security.Claims;
using FIRManagementSystem.Models;
using FIRManagementSystem.Services;
using FIRManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Controllers;

[Authorize]
public class ComplaintsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ComplaintNumberService _complaintNumber;
    private readonly FirNumberService _firNumber;
    private readonly EvidenceService _evidence;
    private readonly NotificationService _notifications;
    private readonly AuditService _audit;

    public static readonly string[] ReviewStatuses =
        { "Submitted", "Under Review", "FIR Registered", "Rejected" };

    public ComplaintsController(ApplicationDbContext db,
        ComplaintNumberService complaintNumber, FirNumberService firNumber,
        EvidenceService evidence, NotificationService notifications,
        AuditService audit)
    {
        _db = db;
        _complaintNumber = complaintNumber;
        _firNumber = firNumber;
        _evidence = evidence;
        _notifications = notifications;
        _audit = audit;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsStaff => User.IsInRole("officer") || User.IsInRole("admin");
    private string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";

    // ---------------- MY COMPLAINTS (citizens see own, staff see all) ----------------
    public async Task<IActionResult> Index(string? reviewStatus, string? search)
    {
        var q = _db.Complaints
            .Include(c => c.CrimeCategory)
            .Include(c => c.PoliceStation)
            .AsQueryable();
        if (!IsStaff) q = q.Where(c => c.CitizenId == CurrentUserId);

        if (!string.IsNullOrWhiteSpace(reviewStatus))
            q = q.Where(c => c.ReviewStatus == reviewStatus);
        if (!string.IsNullOrWhiteSpace(search))
        {
            string s = search.Trim();
            q = q.Where(c => c.ReferenceNumber.Contains(s)
                          || c.IncidentLocation.Contains(s)
                          || c.Description.Contains(s));
        }

        ViewBag.ReviewStatus = reviewStatus;
        ViewBag.Search = search;
        ViewBag.ReviewStatuses = ReviewStatuses;
        var list = await q.OrderByDescending(c => c.SubmittedAt).ToListAsync();
        return View(list);
    }

    // ---------------- FILE A COMPLAINT ----------------
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.Stations = await _db.PoliceStations.OrderBy(s => s.Name).ToListAsync();
        ViewBag.Categories = await _db.CrimeCategories.OrderBy(c => c.Name).ToListAsync();
        return View(new ComplaintCreateVm());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ComplaintCreateVm vm)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Stations = await _db.PoliceStations.OrderBy(s => s.Name).ToListAsync();
            ViewBag.Categories = await _db.CrimeCategories.OrderBy(c => c.Name).ToListAsync();
            return View(vm);
        }

        var station = await _db.PoliceStations.FindAsync(vm.PoliceStationId);
        var category = await _db.CrimeCategories.FindAsync(vm.CrimeCategoryId);
        if (station == null || category == null)
        {
            ModelState.AddModelError("", "Please select a valid police station and crime category.");
            ViewBag.Stations = await _db.PoliceStations.OrderBy(s => s.Name).ToListAsync();
            ViewBag.Categories = await _db.CrimeCategories.OrderBy(c => c.Name).ToListAsync();
            return View(vm);
        }

        var complaint = new Complaint
        {
            ReferenceNumber = await _complaintNumber.GetNextComplaintNumberAsync(),
            CitizenId = CurrentUserId,
            CrimeCategoryId = category.Id,
            PoliceStationId = station.Id,
            IncidentDate = vm.IncidentDate,
            IncidentTime = vm.IncidentTime?.Trim() ?? "",
            IncidentLocation = vm.IncidentLocation.Trim(),
            Description = vm.Description.Trim(),
            SuspectInfo = vm.SuspectInfo?.Trim() ?? "",
            WitnessInfo = vm.WitnessInfo?.Trim() ?? "",
            ReviewStatus = "Submitted",
            SubmittedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Complaints.Add(complaint);
        await _db.SaveChangesAsync();

        // Optional evidence file (complaint category)
        if (vm.EvidenceFile != null && vm.EvidenceFile.Length > 0)
        {
            var (row, error) = await _evidence.SaveAsync(
                vm.EvidenceFile, vm.EvidenceDescription ?? "",
                "complaint", User.Identity?.Name ?? "",
                complaintId: complaint.Id);
            if (error != null)
                TempData["Warning"] = $"Complaint saved, but the evidence file could not be uploaded: {error}";
        }

        await _notifications.CreateAsync(CurrentUserId,
            "Complaint submitted",
            $"Your complaint {complaint.ReferenceNumber} has been submitted and is awaiting review.",
            $"/Complaints/Details/{complaint.Id}");

        return RedirectToAction("Confirmation", new { id = complaint.Id });
    }

    // ---------------- CONFIRMATION (shows the reference number) ----------------
    public async Task<IActionResult> Confirmation(int id)
    {
        var complaint = await _db.Complaints
            .Include(c => c.CrimeCategory)
            .Include(c => c.PoliceStation)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (complaint == null) return NotFound();
        if (!IsStaff && complaint.CitizenId != CurrentUserId) return Forbid();
        return View(complaint);
    }

    // ---------------- DETAILS ----------------
    public async Task<IActionResult> Details(int id)
    {
        var complaint = await _db.Complaints
            .Include(c => c.CrimeCategory)
            .Include(c => c.PoliceStation)
            .Include(c => c.Citizen)
            .Include(c => c.Evidence)
            .Include(c => c.RegisteredFIR)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (complaint == null) return NotFound();
        if (!IsStaff && complaint.CitizenId != CurrentUserId) return Forbid();
        return View(complaint);
    }

    // ---------------- REVIEW (officer / admin) ----------------
    [HttpGet, Authorize(Roles = "officer,admin")]
    public async Task<IActionResult> Review(int id)
    {
        var complaint = await _db.Complaints
            .Include(c => c.CrimeCategory)
            .Include(c => c.PoliceStation)
            .Include(c => c.Citizen)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (complaint == null) return NotFound();
        return View(new ComplaintReviewVm
        {
            ComplaintId = complaint.Id,
            ReviewStatus = complaint.ReviewStatus == "Submitted" ? "Under Review" : complaint.ReviewStatus
        });
    }

    [HttpPost, Authorize(Roles = "officer,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(ComplaintReviewVm vm)
    {
        var complaint = await _db.Complaints
            .Include(c => c.Citizen)
            .FirstOrDefaultAsync(c => c.Id == vm.ComplaintId);
        if (complaint == null) return NotFound();

        if (!ReviewStatuses.Contains(vm.ReviewStatus))
        {
            ModelState.AddModelError("ReviewStatus", "Invalid review status.");
            return View(vm);
        }
        // Review only moves a complaint forward to Under Review or Rejected.
        // "FIR Registered" is set ONLY by RegisterFIR, never by this form.
        if (vm.ReviewStatus != "Under Review" && vm.ReviewStatus != "Rejected")
        {
            ModelState.AddModelError("ReviewStatus",
                "Review can only set 'Under Review' or 'Rejected'. FIR registration is a separate step.");
            return View(vm);
        }
        if (complaint.ReviewStatus == "FIR Registered")
        {
            TempData["Error"] = "This complaint already has an FIR registered — it cannot be reviewed again.";
            return RedirectToAction("Details", new { id = complaint.Id });
        }

        string previous = complaint.ReviewStatus;
        complaint.ReviewStatus = vm.ReviewStatus;
        complaint.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _audit.LogAsync(CurrentUserId, "ComplaintReview", "Complaint",
            complaint.ReferenceNumber, ClientIp);
        await _notifications.CreateAsync(complaint.CitizenId,
            $"Complaint {vm.ReviewStatus.ToLower()}",
            $"Your complaint {complaint.ReferenceNumber} has been marked '{vm.ReviewStatus}' by the police." +
            (string.IsNullOrWhiteSpace(vm.Note) ? "" : $" Note: {vm.Note.Trim()}"),
            $"/Complaints/Details/{complaint.Id}");

        TempData["Success"] = $"Complaint {complaint.ReferenceNumber} marked '{vm.ReviewStatus}' (was '{previous}').";
        return RedirectToAction("Details", new { id = complaint.Id });
    }

    // ---------------- REGISTER FIR FROM A COMPLAINT (officer / admin) ----------------
    [HttpPost, Authorize(Roles = "officer,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterFIR(int id)
    {
        var complaint = await _db.Complaints
            .Include(c => c.CrimeCategory)
            .Include(c => c.PoliceStation)
            .Include(c => c.Citizen)
            .Include(c => c.RegisteredFIR)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (complaint == null) return NotFound();

        if (complaint.ReviewStatus != "Submitted" && complaint.ReviewStatus != "Under Review")
        {
            TempData["Error"] = $"An FIR cannot be registered from this complaint — its status is '{complaint.ReviewStatus}'.";
            return RedirectToAction("Details", new { id });
        }
        if (complaint.RegisteredFIR != null)
        {
            TempData["Error"] = $"An FIR is already registered from this complaint ({complaint.RegisteredFIR.FIRNumber}).";
            return RedirectToAction("Details", new { id });
        }

        var profile = await _db.CitizenProfiles
            .FirstOrDefaultAsync(p => p.UserId == complaint.CitizenId);

        var fir = new FIR
        {
            FIRNumber = await _firNumber.GetNextFirNumberAsync(),
            UserId = complaint.CitizenId,
            CitizenId = complaint.CitizenId,
            ComplaintId = complaint.Id,
            CrimeCategoryId = complaint.CrimeCategoryId,
            PoliceStationId = complaint.PoliceStationId,
            ComplainantName = complaint.Citizen.Name,
            ComplainantPhone = complaint.Citizen.Phone,
            ComplainantAddress = profile?.Address ?? "",
            IncidentDate = complaint.IncidentDate,
            IncidentTime = complaint.IncidentTime,
            Location = complaint.IncidentLocation,
            StationName = complaint.PoliceStation?.Name ?? "",
            CrimeType = complaint.CrimeCategory.Name,
            Description = complaint.Description,
            Status = "registered",
            RegistrationDate = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.FIRs.Add(fir);
        await _db.SaveChangesAsync();

        complaint.ReviewStatus = "FIR Registered";
        complaint.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        _db.FIRStatusHistory.Add(new FIRStatusHistory
        {
            FirId = fir.Id,
            PreviousStatus = "",
            NewStatus = "registered",
            UpdatedBy = User.Identity?.Name ?? "",
            Remarks = $"FIR registered from complaint {complaint.ReferenceNumber}.",
            UpdatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _audit.LogAsync(CurrentUserId, "FIRRegistered", "FIR",
            fir.FIRNumber, ClientIp);
        await _notifications.CreateAsync(complaint.CitizenId,
            "FIR registered",
            $"Your complaint {complaint.ReferenceNumber} has been registered as FIR {fir.FIRNumber}. You can track it online.",
            $"/FIRs/Details/{fir.Id}");

        TempData["Success"] = $"FIR {fir.FIRNumber} registered from complaint {complaint.ReferenceNumber}.";
        return RedirectToAction("Details", "FIRs", new { id = fir.Id });
    }
}
