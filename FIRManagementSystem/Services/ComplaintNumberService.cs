// ComplaintNumberService — year-wise complaint reference number:
// CMP/2026/0001, CMP/2026/0002... Mirrors FirNumberService.
// The Complaint_Number_Seq table holds one counter per year.
using FIRManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Services;

public class ComplaintNumberService
{
    private readonly ApplicationDbContext _db;

    public ComplaintNumberService(ApplicationDbContext db) => _db = db;

    public async Task<string> GetNextComplaintNumberAsync()
    {
        int year = DateTime.UtcNow.Year;

        // No transaction here — the in-memory database does not support them.
        // Get the row (or create it), +1, save.
        var seq = await _db.Complaint_Number_Seq
            .SingleOrDefaultAsync(s => s.Year == year);
        if (seq == null)
        {
            seq = new ComplaintNumberSeq { Year = year, LastNumber = 0 };
            _db.Complaint_Number_Seq.Add(seq);
        }
        seq.LastNumber++;
        await _db.SaveChangesAsync();

        return $"CMP/{year}/{seq.LastNumber:D4}";
    }
}
