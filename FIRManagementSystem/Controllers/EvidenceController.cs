// EvidenceController — upload + download of evidence files.
// Files live under App_Data/evidence (outside wwwroot) and are only served
// through these actions, with role checks:
//   - citizens may download ONLY complaint-category evidence on their own
//     FIRs/complaints; investigation evidence is staff-only.
//   - officers/admins may download all evidence.
// Every download is written to the audit log.
using System.Security.Claims;
using FIRManagementSystem.Models;
using FIRManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Controllers;

[Authorize]
public class EvidenceController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly EvidenceService _evidence;
    private readonly AuditService _audit;

    public EvidenceController(ApplicationDbContext db,
        EvidenceService evidence, AuditService audit)
    {
        _db = db;
        _evidence = evidence;
        _audit = audit;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsStaff => User.IsInRole("officer") || User.IsInRole("admin");
    private string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";

    // Upload investigation evidence for a FIR (staff only)
    [HttpPost, Authorize(Roles = "officer,admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(int firId, IFormFile file,
        string? description, int? investigationId)
    {
        var fir = await _db.FIRs.FindAsync(firId);
        if (fir == null || fir.IsDeleted) return NotFound();

        var (row, error) = await _evidence.SaveAsync(
            file, description ?? "", "investigation",
            User.Identity?.Name ?? "", firId: firId,
            investigationId: investigationId);
        if (error != null)
        {
            TempData["Error"] = $"Upload failed: {error}";
            return RedirectToAction("Details", "FIRs", new { id = firId });
        }
        TempData["Success"] = $"Evidence '{row!.FileName}' uploaded.";
        return RedirectToAction("Details", "FIRs", new { id = firId });
    }

    // Download with role checks
    [HttpGet]
    public async Task<IActionResult> Download(int id)
    {
        var ev = await _db.Evidence
            .Include(e => e.FIR)
            .Include(e => e.Complaint)
            .FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        if (!IsStaff)
        {
            bool own = false;
            if (ev.Category == "complaint")
            {
                if (ev.FIRId.HasValue && ev.FIR != null)
                    own = ev.FIR.CitizenId == CurrentUserId || ev.FIR.UserId == CurrentUserId;
                else if (ev.ComplaintId.HasValue && ev.Complaint != null)
                    own = ev.Complaint.CitizenId == CurrentUserId;
            }
            if (!own) return Forbid();
        }

        string fullPath = Path.Combine(_evidence.EvidenceFolder, ev.StoredFilePath);
        if (!System.IO.File.Exists(fullPath)) return NotFound();

        await _audit.LogAsync(CurrentUserId, "EvidenceDownload", "Evidence",
            ev.Id.ToString(), ClientIp);

        string contentType = ev.FileType switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => "application/octet-stream"
        };
        return PhysicalFile(fullPath, contentType, ev.FileName);
    }
}
