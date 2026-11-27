// EvidenceService — validate + store uploaded evidence files.
// Rules: .jpg / .jpeg / .png / .pdf ONLY, max 10 MB. Executables, scripts
// and archives (.exe, .bat, .js, .zip, ...) are rejected.
// Files are stored with a GUID filename under App_Data/evidence — OUTSIDE
// wwwroot, so they are never served as static files. Download goes through
// EvidenceController, which enforces the role checks.
using FIRManagementSystem.Models;

namespace FIRManagementSystem.Services;

public class EvidenceService
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;

    public static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".pdf" };
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;   // 10 MB

    public EvidenceService(ApplicationDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public string EvidenceFolder
    {
        get
        {
            string folder = Path.Combine(_env.ContentRootPath, "App_Data", "evidence");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    // Validate + save one file. Returns (Evidence row, Error message).
    // Exactly one of the two is set: row on success, error on failure.
    public async Task<(Evidence? Row, string? Error)> SaveAsync(
        IFormFile file, string description, string category,
        string uploadedBy, int? firId = null, int? complaintId = null,
        int? investigationId = null)
    {
        if (file == null || file.Length == 0)
            return (null, "No file was selected.");

        if (file.Length > MaxFileSizeBytes)
            return (null, "File is too large — maximum size is 10 MB.");

        string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            return (null, $"File type '{ext}' is not allowed. Only JPG, PNG and PDF files are accepted.");

        string storedName = Guid.NewGuid().ToString("N") + ext;
        string fullPath = Path.Combine(EvidenceFolder, storedName);
        await using (var stream = new FileStream(fullPath, FileMode.CreateNew))
        {
            await file.CopyToAsync(stream);
        }

        var row = new Evidence
        {
            FIRId = firId,
            ComplaintId = complaintId,
            InvestigationId = investigationId,
            FileName = Path.GetFileName(file.FileName),
            StoredFilePath = storedName,
            FileType = ext,
            FileSize = file.Length,
            Description = description?.Trim() ?? "",
            Category = category,
            UploadedBy = uploadedBy,
            UploadedAt = DateTime.UtcNow
        };
        _db.Evidence.Add(row);
        await _db.SaveChangesAsync();
        return (row, null);
    }
}
