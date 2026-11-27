// OfficerController — officer console (officer + admin).
// View all FIRs, assign an officer, change status (registered ->
// investigation -> chargesheet -> closed) and write an investigation note.
// Every status change creates a timeline entry in FIRStatusHistory.
// Assigning an officer auto-creates an Investigation; closing / chargesheet
// completes it. Officers can also log investigation activities and add
// suspects and witnesses to a FIR.
using System.Security.Claims;
using FIRManagementSystem.Models;
using FIRManagementSystem.Services;
using FIRManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Controllers;

[Authorize(Roles = "officer,admin")]
public class OfficerController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly NotificationService _notifications;
    private readonly AuditService _audit;

    public static readonly string[] Statuses =
        { "registered", "investigation", "chargesheet", "closed" };

    public OfficerController(ApplicationDbContext db,
        NotificationService notifications, AuditService audit)
    {
        _db = db;
        _notifications = notifications;
        _audit = audit;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";

    // Console: all FIRs (filter: status / station / search)
    public async Task<IActionResult> Index(string? status, string? station, string? search)
    {
        var q = _db.FIRs.Where(f => !f.IsDeleted).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(f => f.Status == status);
        if (!string.IsNullOrWhiteSpace(station)) q = q.Where(f => f.StationName == station);
        if (!string.IsNullOrWhiteSpace(search))
        {
            string s = search.Trim();
            q = q.Where(f => f.FIRNumber.Contains(s) || f.CrimeType.Contains(s)
                          || f.ComplainantName.Contains(s) || f.Location.Contains(s));
        }

        ViewBag.Status = status;
        ViewBag.Station = station;
        ViewBag.Search = search;
        ViewBag.Stations = await _db.PoliceStations.OrderBy(s => s.Name).ToListAsync();
        ViewBag.Officers = await OfficerRowsAsync();

        var list = await q.OrderByDescending(f => f.CreatedAt).ToListAsync();
        return View(list);
    }

    // Officer rows for dropdowns: PoliceOfficer joined with its User
    private async Task<List<PoliceOfficer>> OfficerRowsAsync()
        => await _db.PoliceOfficers
            .Include(o => o.User).Include(o => o.Station)
            .OrderBy(o => o.User.Name).ToListAsync();

    // Update one FIR: status + assigned officer + note
    [HttpGet]
    public async Task<IActionResult> Update(int id)
    {
        var fir = await _db.FIRs.FindAsync(id);
        if (fir == null || fir.IsDeleted) return NotFound();

        ViewBag.Fir = fir;
        ViewBag.Statuses = Statuses;
        ViewBag.Officers = await OfficerRowsAsync();
        ViewBag.Timeline = await _db.FIRStatusHistory
            .Where(h => h.FirId == id).OrderBy(h => h.UpdatedAt).ToListAsync();
        ViewBag.Investigation = await _db.Investigations
            .Include(i => i.Activities)
            .Include(i => i.Officer).ThenInclude(o => o.User)
            .Where(i => i.FIRId == id)
            .OrderByDescending(i => i.CreatedAt).FirstOrDefaultAsync();
        ViewBag.Suspects = await _db.Suspects.Where(s => s.FIRId == id).ToListAsync();
        ViewBag.Witnesses = await _db.Witnesses.Where(w => w.FIRId == id).ToListAsync();
        return View(new FirUpdateVm
        {
            FirId = fir.Id,
            Status = fir.Status,
            AssignedOfficer = fir.AssignedOfficer
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(FirUpdateVm vm)
    {
        var fir = await _db.FIRs.FindAsync(vm.FirId);
        if (fir == null || fir.IsDeleted) return NotFound();

        if (!ModelState.IsValid || !Statuses.Contains(vm.Status))
        {
            if (!Statuses.Contains(vm.Status))
                ModelState.AddModelError("Status", "Invalid status.");
            ViewBag.Fir = fir;
            ViewBag.Statuses = Statuses;
            ViewBag.Officers = await OfficerRowsAsync();
            ViewBag.Timeline = await _db.FIRStatusHistory
                .Where(h => h.FirId == vm.FirId).OrderBy(h => h.UpdatedAt).ToListAsync();
            ViewBag.Investigation = await _db.Investigations
                .Include(i => i.Activities)
                .Include(i => i.Officer).ThenInclude(o => o.User)
                .Where(i => i.FIRId == vm.FirId)
                .OrderByDescending(i => i.CreatedAt).FirstOrDefaultAsync();
            ViewBag.Suspects = await _db.Suspects.Where(s => s.FIRId == vm.FirId).ToListAsync();
            ViewBag.Witnesses = await _db.Witnesses.Where(w => w.FIRId == vm.FirId).ToListAsync();
            return View(vm);
        }

        string previousStatus = fir.Status;
        string officerName = User.Identity?.Name ?? "";
        PoliceOfficer? assignedOfficer = null;

        // AssignedOfficer comes from the dropdown as the officer User name
        if (!string.IsNullOrWhiteSpace(vm.AssignedOfficer))
        {
            assignedOfficer = await _db.PoliceOfficers
                .Include(o => o.User)
                .FirstOrDefaultAsync(o => o.User.Name == vm.AssignedOfficer.Trim());
            if (assignedOfficer != null)
                officerName = $"{assignedOfficer.User.Name} ({assignedOfficer.BadgeNo})";
        }

        fir.Status = vm.Status;
        fir.AssignedOfficer = vm.AssignedOfficer?.Trim() ?? "";
        fir.InvestigatingOfficerId = assignedOfficer?.Id;
        fir.UpdatedAt = DateTime.UtcNow;

        _db.FIRStatusHistory.Add(new FIRStatusHistory
        {
            FirId = fir.Id,
            PreviousStatus = previousStatus,
            NewStatus = vm.Status,
            UpdatedBy = officerName,
            Remarks = vm.Note.Trim(),
            UpdatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        // --- Investigation lifecycle ---
        if (assignedOfficer != null)
        {
            var active = await _db.Investigations
                .FirstOrDefaultAsync(i => i.FIRId == fir.Id && i.Status == "active");
            if (active == null)
            {
                _db.Investigations.Add(new Investigation
                {
                    FIRId = fir.Id,
                    OfficerId = assignedOfficer.Id,
                    StartDate = DateTime.UtcNow,
                    Status = "active",
                    Findings = "",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
                await _notifications.CreateAsync(assignedOfficer.UserId,
                    "FIR assigned to you",
                    $"FIR {fir.FIRNumber} ({fir.CrimeType}) has been assigned to you for investigation.",
                    $"/Officer/Update/{fir.Id}");
                await _notifications.CreateAsync(fir.CitizenId,
                    "Officer assigned to your FIR",
                    $"Officer {assignedOfficer.User.Name} has been assigned to FIR {fir.FIRNumber}.",
                    $"/FIRs/Details/{fir.Id}");
            }
            else if (active.OfficerId != assignedOfficer.Id)
            {
                active.OfficerId = assignedOfficer.Id;
                active.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
            }
        }

        if (vm.Status == "chargesheet" || vm.Status == "closed")
        {
            var activeList = await _db.Investigations
                .Where(i => i.FIRId == fir.Id && i.Status == "active").ToListAsync();
            foreach (var inv in activeList)
            {
                inv.Status = "completed";
                inv.UpdatedAt = DateTime.UtcNow;
            }
            if (activeList.Count > 0)
            {
                await _db.SaveChangesAsync();
                await _notifications.CreateAsync(fir.CitizenId,
                    vm.Status == "closed" ? "Your FIR has been closed" : "Chargesheet filed for your FIR",
                    $"FIR {fir.FIRNumber} is now '{StatusLabel(vm.Status)}'. The investigation is marked completed.",
                    $"/FIRs/Details/{fir.Id}");
            }
        }
        else if (previousStatus != vm.Status)
        {
            await _notifications.CreateAsync(fir.CitizenId,
                $"FIR status updated: {StatusLabel(vm.Status)}",
                $"FIR {fir.FIRNumber} is now '{StatusLabel(vm.Status)}'.",
                $"/FIRs/Details/{fir.Id}");
        }

        await _audit.LogAsync(CurrentUserId, "FIRStatusChange", "FIR",
            fir.FIRNumber, ClientIp);

        TempData["Success"] = $"FIR {fir.FIRNumber} updated — status: {StatusLabel(vm.Status)}.";
        return RedirectToAction("Index");
    }

    // ---------------- INVESTIGATION ACTIVITIES ----------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddActivity(InvestigationActivityVm vm)
    {
        var inv = await _db.Investigations
            .Include(i => i.FIR)
            .FirstOrDefaultAsync(i => i.Id == vm.InvestigationId);
        if (inv == null) return NotFound();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Activity type and notes are required.";
            return RedirectToAction("Update", new { id = inv.FIRId });
        }

        _db.InvestigationActivities.Add(new InvestigationActivity
        {
            InvestigationId = inv.Id,
            ActivityType = vm.ActivityType.Trim(),
            Notes = vm.Notes.Trim(),
            CreatedBy = User.Identity?.Name ?? "",
            CreatedAt = DateTime.UtcNow
        });
        inv.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _notifications.CreateAsync(inv.FIR.CitizenId,
            "Investigation update",
            $"New activity on FIR {inv.FIR.FIRNumber}: {vm.ActivityType.Trim()}.",
            $"/FIRs/Details/{inv.FIRId}");

        TempData["Success"] = "Investigation activity added.";
        return RedirectToAction("Update", new { id = inv.FIRId });
    }

    // ---------------- SUSPECTS / WITNESSES ----------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSuspect(SuspectVm vm)
    {
        var fir = await _db.FIRs.FindAsync(vm.FirId);
        if (fir == null || fir.IsDeleted) return NotFound();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Suspect name is required.";
            return RedirectToAction("Update", new { id = vm.FirId });
        }
        _db.Suspects.Add(new Suspect
        {
            FIRId = fir.Id,
            Name = vm.Name.Trim(),
            Description = vm.Description?.Trim() ?? "",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Suspect '{vm.Name.Trim()}' added to FIR {fir.FIRNumber}.";
        return RedirectToAction("Update", new { id = fir.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWitness(WitnessVm vm)
    {
        var fir = await _db.FIRs.FindAsync(vm.FirId);
        if (fir == null || fir.IsDeleted) return NotFound();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Witness name and statement are required.";
            return RedirectToAction("Update", new { id = vm.FirId });
        }
        _db.Witnesses.Add(new Witness
        {
            FIRId = fir.Id,
            Name = vm.Name.Trim(),
            Phone = vm.Phone?.Trim() ?? "",
            Statement = vm.Statement.Trim(),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Witness '{vm.Name.Trim()}' added to FIR {fir.FIRNumber}.";
        return RedirectToAction("Update", new { id = fir.Id });
    }

    public static string StatusLabel(string status) => status switch
    {
        "registered" => "Registered",
        "investigation" => "Under Investigation",
        "chargesheet" => "Chargesheet Filed",
        "closed" => "Closed",
        _ => status
    };
}
