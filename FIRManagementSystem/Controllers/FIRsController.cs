// FIRsController — view FIRs, timeline, print, public track + verify.
// FIRs are NEVER filed directly here (v7): a citizen files a Complaint and
// staff register the FIR from it (ComplaintsController.RegisterFIR).
// Details: only owner / officer / admin. Track/Verify: public, no personal data.
using System.Security.Claims;
using FIRManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using QRCoder;

namespace FIRManagementSystem.Controllers;

[Authorize]
public class FIRsController : Controller
{
    private readonly ApplicationDbContext _db;

    public FIRsController(ApplicationDbContext db) => _db = db;

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsStaff => User.IsInRole("officer") || User.IsInRole("admin");

    // ---------------- MY FIRs (search + status filter) ----------------
    public async Task<IActionResult> Index(string? search, string? status)
    {
        var q = _db.FIRs.Where(f => !f.IsDeleted).AsQueryable();
        if (!IsStaff) q = q.Where(f => f.CitizenId == CurrentUserId || f.UserId == CurrentUserId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            string s = search.Trim();
            q = q.Where(f => f.FIRNumber.Contains(s) || f.CrimeType.Contains(s)
                          || f.Location.Contains(s) || f.ComplainantName.Contains(s));
        }
        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(f => f.Status == status);

        ViewBag.Search = search;
        ViewBag.Status = status;
        var list = await q.OrderByDescending(f => f.CreatedAt).ToListAsync();
        return View(list);
    }

    // ---------------- DETAILS (timeline + suspects + witnesses + evidence + investigation) ----------------
    public async Task<IActionResult> Details(int id)
    {
        var fir = await _db.FIRs
            .Include(f => f.FIRStatusHistory)
            .Include(f => f.Suspects)
            .Include(f => f.Witnesses)
            .Include(f => f.Evidence)
            .Include(f => f.Complaint).ThenInclude(c => c!.Evidence)
            .Include(f => f.Investigations).ThenInclude(i => i.Activities)
            .FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted);
        if (fir == null) return NotFound();
        if (!IsStaff && fir.CitizenId != CurrentUserId && fir.UserId != CurrentUserId) return Forbid();

        ViewBag.Timeline = fir.FIRStatusHistory.OrderBy(h => h.UpdatedAt).ToList();
        // Evidence uploaded with the original complaint is not linked to the
        // FIR row itself — surface it here so nothing is hidden.
        ViewBag.ComplaintEvidence = fir.Complaint?.Evidence.ToList() ?? new List<Evidence>();
        return View(fir);
    }

    // ---------------- PRINT (printable copy) ----------------
    public async Task<IActionResult> Print(int id)
    {
        var fir = await _db.FIRs
            .Include(f => f.Suspects)
            .FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted);
        if (fir == null) return NotFound();
        if (!IsStaff && fir.CitizenId != CurrentUserId && fir.UserId != CurrentUserId) return Forbid();
        return View(fir);
    }

    // ---------------- PDF RECEIPT (QuestPDF + QR code to public Track) ----------------
    public async Task<IActionResult> ReceiptPdf(int id)
    {
        var fir = await _db.FIRs
            .FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted);
        if (fir == null) return NotFound();
        if (!IsStaff && fir.CitizenId != CurrentUserId && fir.UserId != CurrentUserId) return Forbid();

        string trackUrl = Url.Action("Track", "FIRs", null, Request.Scheme)
            + "?firNumber=" + Uri.EscapeDataString(fir.FIRNumber);

        byte[] qrPng;
        using (var qr = new QRCodeGenerator())
        using (var data = qr.CreateQrCode(trackUrl, QRCodeGenerator.ECCLevel.Q))
        {
            var png = new PngByteQRCode(data);
            qrPng = png.GetGraphic(6);
        }

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(50);
                page.DefaultTextStyle(x => x.FontSize(11));

                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text("FIR MANAGEMENT SYSTEM").Bold().FontSize(18).FontColor("#0b1f3a");
                    col.Item().AlignCenter().Text("Rajkot Police — FIR Acknowledgement Receipt").FontSize(12).FontColor("#f0b429");
                    col.Item().LineHorizontal(2).LineColor("#0b1f3a");
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(6);
                    col.Item().Text($"FIR Number: {fir.FIRNumber}").Bold().FontSize(14);
                    col.Item().Text($"Citizen: {fir.ComplainantName}");
                    col.Item().Text($"Incident Date / Time: {fir.IncidentDate:dd MMM yyyy} {fir.IncidentTime}");
                    col.Item().Text($"Incident Location: {fir.Location}");
                    col.Item().Text($"Police Station: {fir.StationName}");
                    col.Item().Text($"Crime Type: {fir.CrimeType}");
                    col.Item().Text($"Description: {fir.Description}");
                    col.Item().Text($"Registration Date: {fir.RegistrationDate:dd MMM yyyy, hh:mm tt}");
                    col.Item().Text($"Status: {fir.Status}");
                    col.Item().Text($"Generated On: {DateTime.UtcNow:dd MMM yyyy, hh:mm tt} UTC");
                    col.Item().PaddingTop(12).AlignCenter().Text("Scan to track this FIR online:").FontSize(10);
                    col.Item().AlignCenter().Width(140).Image(qrPng);
                    col.Item().AlignCenter().Text(trackUrl).FontSize(9).FontColor("#555555");
                });

                page.Footer().AlignCenter().Text("This is a system-generated acknowledgement receipt.")
                    .FontSize(9).FontColor("#888888");
            });
        });

        byte[] bytes = pdf.GeneratePdf();
        return File(bytes, "application/pdf", $"FIR-Receipt-{fir.FIRNumber.Replace('/', '-')}.pdf");
    }

    // ---------------- PRINT-OPTIMISED RECEIPT VIEW (fallback if PDF is unavailable) ----------------
    public async Task<IActionResult> Receipt(int id)
    {
        var fir = await _db.FIRs
            .FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted);
        if (fir == null) return NotFound();
        if (!IsStaff && fir.CitizenId != CurrentUserId && fir.UserId != CurrentUserId) return Forbid();
        ViewBag.TrackUrl = Url.Action("Track", "FIRs", null, Request.Scheme)
            + "?firNumber=" + Uri.EscapeDataString(fir.FIRNumber);
        return View(fir);
    }

    // ---------------- TRACK STATUS (public — no login) ----------------
    [HttpGet, AllowAnonymous]
    public IActionResult Track() => View();

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Track(string firNumber)
    {
        if (string.IsNullOrWhiteSpace(firNumber))
        {
            ModelState.AddModelError("", "Enter the FIR number (e.g. FIR/2026/0001).");
            return View();
        }

        var fir = await _db.FIRs
            .Include(f => f.FIRStatusHistory)
            .FirstOrDefaultAsync(f => f.FIRNumber == firNumber.Trim() && !f.IsDeleted);
        if (fir == null)
        {
            ModelState.AddModelError("", $"FIR number {firNumber.Trim()} not found. Please check the number and try again.");
            return View();
        }

        // Public view: personal details (phone/address) are not shown
        ViewBag.Found = true;
        ViewBag.Timeline = fir.FIRStatusHistory.OrderBy(h => h.UpdatedAt).ToList();
        return View(fir);
    }

    // ---------------- VERIFY (public — minimal facts only) ----------------
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Verify(string? firNumber)
    {
        if (string.IsNullOrWhiteSpace(firNumber)) return View((FIR?)null);

        var fir = await _db.FIRs
            .FirstOrDefaultAsync(f => f.FIRNumber == firNumber.Trim() && !f.IsDeleted);
        // Only FIR number, crime type, station and status are shown — no
        // name, phone or address, ever.
        return View(fir);
    }
}
