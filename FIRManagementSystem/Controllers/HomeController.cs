// HomeController — dashboard + error page.
// All dashboard numbers come from the REAL database (no sample data —
// the counts come from real FIRs only, not constants).
// If there is no FIR, counts will be 0 and the view shows an honest empty state.
using FIRManagementSystem.Models;
using FIRManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var firs = _db.FIRs.AsQueryable();

        int total = await firs.CountAsync();

        var vm = new DashboardVm
        {
            TotalFirs = total,
            Registered = await firs.CountAsync(f => f.Status == "registered"),
            UnderInvestigation = await firs.CountAsync(f => f.Status == "investigation"),
            ChargesheetFiled = await firs.CountAsync(f => f.Status == "chargesheet"),
            Closed = await firs.CountAsync(f => f.Status == "closed"),

            ByStatus = await firs.GroupBy(f => f.Status)
                .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).ToListAsync(),

            ByCrimeType = await firs.GroupBy(f => f.CrimeType)
                .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).Take(10).ToListAsync(),

            ByStation = await firs.GroupBy(f => f.StationName)
                .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).ToListAsync(),

            // Monthly trend — last 6 months. (Bring the dates into memory and group
            // them there — DateTime.ToString("yyyy-MM") does not translate to SQL.)
            ByMonth = (await firs.Select(f => f.CreatedAt).ToListAsync())
                .GroupBy(d => d.ToString("yyyy-MM"))
                .Select(g => new NameCount { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Name).Take(6).OrderBy(x => x.Name).ToList(),

            RecentFirs = await firs.OrderByDescending(f => f.CreatedAt).Take(5)
                .Select(f => new FIRRow
                {
                    Id = f.Id,
                    FIRNumber = f.FIRNumber,
                    CrimeType = f.CrimeType,
                    StationName = f.StationName,
                    Status = f.Status,
                    CreatedAt = f.CreatedAt
                }).ToListAsync()
        };

        vm.ClearanceRate = total == 0 ? 0 : Math.Round(vm.Closed * 100.0 / total, 1);
        return View(vm);
    }

    [AllowAnonymous]
    public IActionResult Error() => View();
}
