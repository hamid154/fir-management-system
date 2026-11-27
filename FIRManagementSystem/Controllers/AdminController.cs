// AdminController — admin only: dashboard + reports, stations CRUD,
// users list, officers list + create.
// Creating an officer creates a User (role officer) + a PoliceOfficer row
// (badge no. + station). All staff actions are written to the audit log.
using System.Security.Claims;
using System.Text;
using FIRManagementSystem.Models;
using FIRManagementSystem.Services;
using FIRManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Controllers;

[Authorize(Roles = "admin")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly AuditService _audit;

    public AdminController(ApplicationDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";

    // ---------------- DASHBOARD (real data + charts) ----------------
    public async Task<IActionResult> Index()
    {
        var firs = _db.FIRs.Where(f => !f.IsDeleted);

        // Monthly FIR counts — last 6 months (in-memory grouping for dates)
        var monthKeys = Enumerable.Range(0, 6)
            .Select(i => DateTime.UtcNow.AddMonths(-5 + i).ToString("yyyy-MM"))
            .ToList();
        var monthCounts = (await firs.Select(f => f.CreatedAt).ToListAsync())
            .GroupBy(d => d.ToString("yyyy-MM"))
            .ToDictionary(g => g.Key, g => g.Count());

        var byCategory = await firs.GroupBy(f => f.CrimeType)
            .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ToListAsync();
        var byStatus = await firs.GroupBy(f => f.Status)
            .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ToListAsync();
        var byStation = await firs.GroupBy(f => f.StationName)
            .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ToListAsync();

        var recentHistory = await _db.FIRStatusHistory
            .OrderByDescending(h => h.UpdatedAt).Take(10).ToListAsync();
        var recentAudits = await _db.AuditLogs
            .OrderByDescending(a => a.Timestamp).Take(10).ToListAsync();

        var activities = recentHistory.Select(h => new ActivityRow
        {
            When = h.UpdatedAt,
            Text = $"FIR status: {h.PreviousStatus} -> {h.NewStatus} ({h.UpdatedBy})",
            Link = ""
        }).Concat(recentAudits.Select(a => new ActivityRow
        {
            When = a.Timestamp,
            Text = $"{a.Action} — {a.EntityName} {a.EntityId}",
            Link = ""
        }))
        .OrderByDescending(a => a.When).Take(10).ToList();

        var vm = new AdminDashboardVm
        {
            TotalFirs = await firs.CountAsync(),
            TotalCitizens = await _db.Users.CountAsync(u => u.Role == "citizen"),
            TotalOfficers = await _db.PoliceOfficers.CountAsync(),
            PendingComplaints = await _db.Complaints.CountAsync(c =>
                c.ReviewStatus == "Submitted" || c.ReviewStatus == "Under Review"),
            RegisteredFirs = await firs.CountAsync(f => f.Status == "registered"),
            ActiveInvestigations = await _db.Investigations.CountAsync(i => i.Status == "active"),
            CompletedInvestigations = await _db.Investigations.CountAsync(i => i.Status == "completed"),
            ClosedCases = await firs.CountAsync(f => f.Status == "closed"),
            MonthLabels = monthKeys,
            MonthCounts = monthKeys.Select(k => monthCounts.TryGetValue(k, out int c) ? c : 0).ToList(),
            CategoryLabels = byCategory.Select(x => x.Name).ToList(),
            CategoryCounts = byCategory.Select(x => x.Count).ToList(),
            StatusLabels = byStatus.Select(x => x.Name).ToList(),
            StatusCounts = byStatus.Select(x => x.Count).ToList(),
            ByMonth = monthKeys.Select(k => new NameCount
            {
                Name = k,
                Count = monthCounts.TryGetValue(k, out int c) ? c : 0
            }).ToList(),
            ByCategory = byCategory,
            ByStation = byStation,
            RecentActivities = activities
        };
        return View(vm);
    }

    // ---------------- REPORTS ----------------
    public async Task<IActionResult> Reports()
    {
        var firs = _db.FIRs.Where(f => !f.IsDeleted);
        ViewBag.ByMonth = (await firs.Select(f => f.CreatedAt).ToListAsync())
            .GroupBy(d => d.ToString("yyyy-MM"))
            .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Name).Take(12).ToList();
        ViewBag.ByCategory = await firs.GroupBy(f => f.CrimeType)
            .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ToListAsync();
        ViewBag.ByStation = await firs.GroupBy(f => f.StationName)
            .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ToListAsync();
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(string type)
    {
        var firs = _db.FIRs.Where(f => !f.IsDeleted);
        var sb = new StringBuilder();
        switch ((type ?? "").ToLowerInvariant())
        {
            case "category":
            {
                sb.AppendLine("CrimeType,Count");
                var rows = await firs.GroupBy(f => f.CrimeType)
                    .Select(g => new { Name = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count).ToListAsync();
                foreach (var r in rows) sb.AppendLine($"\"{r.Name}\",{r.Count}");
                return File(Encoding.UTF8.GetBytes(sb.ToString()),
                    "text/csv", "fir-report-category.csv");
            }
            case "station":
            {
                sb.AppendLine("Station,Count");
                var rows = await firs.GroupBy(f => f.StationName)
                    .Select(g => new { Name = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count).ToListAsync();
                foreach (var r in rows) sb.AppendLine($"\"{r.Name}\",{r.Count}");
                return File(Encoding.UTF8.GetBytes(sb.ToString()),
                    "text/csv", "fir-report-station.csv");
            }
            default: // monthly
            {
                sb.AppendLine("Month,Count");
                var rows = (await firs.Select(f => f.CreatedAt).ToListAsync())
                    .GroupBy(d => d.ToString("yyyy-MM"))
                    .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
                    .OrderBy(x => x.Name).ToList();
                foreach (var r in rows) sb.AppendLine($"{r.Name},{r.Count}");
                return File(Encoding.UTF8.GetBytes(sb.ToString()),
                    "text/csv", "fir-report-monthly.csv");
            }
        }
    }

    // ---------------- STATIONS ----------------
    public async Task<IActionResult> Stations()
    {
        var list = await _db.PoliceStations.OrderBy(s => s.Name).ToListAsync();
        return View(list);
    }

    [HttpGet]
    public IActionResult CreateStation() => View(new PoliceStation());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStation(PoliceStation station)
    {
        if (await _db.PoliceStations.AnyAsync(s => s.Name == station.Name.Trim()))
            ModelState.AddModelError("Name", "A station with this name already exists.");
        if (!ModelState.IsValid) return View(station);

        station.Name = station.Name.Trim();
        station.CreatedAt = DateTime.UtcNow;
        _db.PoliceStations.Add(station);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(CurrentUserId, "StationCreate", "PoliceStation",
            station.Id.ToString(), ClientIp);
        TempData["Success"] = $"Station '{station.Name}' added.";
        return RedirectToAction("Stations");
    }

    [HttpGet]
    public async Task<IActionResult> EditStation(int id)
    {
        var station = await _db.PoliceStations.FindAsync(id);
        return station == null ? NotFound() : View(station);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditStation(PoliceStation station)
    {
        if (await _db.PoliceStations.AnyAsync(s => s.Name == station.Name.Trim() && s.Id != station.Id))
            ModelState.AddModelError("Name", "A station with this name already exists.");
        if (!ModelState.IsValid) return View(station);

        var existing = await _db.PoliceStations.FindAsync(station.Id);
        if (existing == null) return NotFound();
        existing.Name = station.Name.Trim();
        existing.Area = station.Area?.Trim() ?? "";
        existing.City = station.City?.Trim() ?? "";
        existing.Phone = station.Phone?.Trim() ?? "";
        await _db.SaveChangesAsync();
        await _audit.LogAsync(CurrentUserId, "StationEdit", "PoliceStation",
            station.Id.ToString(), ClientIp);
        TempData["Success"] = "Station updated.";
        return RedirectToAction("Stations");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteStation(int id)
    {
        var station = await _db.PoliceStations.FindAsync(id);
        if (station == null) return NotFound();

        // Do not delete a station that has FIRs or officers (data integrity)
        bool hasFirs = await _db.FIRs.AnyAsync(f => f.StationName == station.Name);
        bool hasOfficers = await _db.PoliceOfficers.AnyAsync(o => o.StationId == station.Id);
        if (hasFirs || hasOfficers)
        {
            TempData["Error"] = $"Station '{station.Name}' cannot be deleted — it has FIRs or officers.";
            return RedirectToAction("Stations");
        }

        _db.PoliceStations.Remove(station);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(CurrentUserId, "StationDelete", "PoliceStation",
            id.ToString(), ClientIp);
        TempData["Success"] = $"Station '{station.Name}' deleted.";
        return RedirectToAction("Stations");
    }

    // ---------------- USERS / OFFICERS ----------------
    public async Task<IActionResult> Users(string? role)
    {
        var q = _db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(role)) q = q.Where(u => u.Role == role);
        ViewBag.Role = role;
        return View(await q.OrderBy(u => u.Name).ToListAsync());
    }

    public async Task<IActionResult> Officers()
    {
        var officers = await _db.PoliceOfficers
            .Include(o => o.User).Include(o => o.Station)
            .OrderBy(o => o.User.Name).ToListAsync();
        return View(officers);
    }

    // Create an officer account (only admin can do this — no OTP, created directly)
    [HttpGet]
    public async Task<IActionResult> CreateOfficer()
    {
        ViewBag.Stations = await _db.PoliceStations.OrderBy(s => s.Name).ToListAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOfficer(string name, string email, string phone,
        string password, string badgeNo, int stationId)
    {
        ViewBag.Stations = await _db.PoliceStations.OrderBy(s => s.Name).ToListAsync();

        var station = await _db.PoliceStations.FindAsync(stationId);
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email)
            || string.IsNullOrWhiteSpace(password) || password.Length < 8
            || string.IsNullOrWhiteSpace(badgeNo) || station == null)
        {
            TempData["Error"] = "Fill in all fields — the password must be at least 8 characters and a station must be selected.";
            return View();
        }

        email = email.Trim().ToLower();
        if (await _db.Users.AnyAsync(u => u.Email == email))
        {
            TempData["Error"] = "An account with this email already exists.";
            return View();
        }
        if (await _db.PoliceOfficers.AnyAsync(o => o.BadgeNo == badgeNo.Trim()))
        {
            TempData["Error"] = "An officer with this badge number already exists.";
            return View();
        }

        string salt = PasswordService.CreateSalt();
        var user = new User
        {
            Name = name.Trim(),
            Email = email,
            Phone = phone?.Trim() ?? "",
            PasswordHash = PasswordService.HashPassword(password, salt),
            Salt = salt,
            Role = "officer",
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        _db.PoliceOfficers.Add(new PoliceOfficer
        {
            UserId = user.Id,
            BadgeNo = badgeNo.Trim(),
            StationId = station.Id,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _audit.LogAsync(CurrentUserId, "OfficerCreate", "User",
            user.Id.ToString(), ClientIp);
        TempData["Success"] = $"Officer '{name.Trim()}' created ({badgeNo.Trim()}, {station.Name}).";
        return RedirectToAction("Officers");
    }
}
