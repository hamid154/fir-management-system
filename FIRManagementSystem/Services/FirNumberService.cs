// FirNumberService — year-wise FIR number: FIR/2026/0001, FIR/2026/0002...
// The FIR_Number_Seq table holds one counter per year.
// We increment the counter so two FIRs never get the same number.
using FIRManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Services;

public class FirNumberService
{
    private readonly ApplicationDbContext _db;

    public FirNumberService(ApplicationDbContext db) => _db = db;

    public async Task<string> GetNextFirNumberAsync()
    {
        int year = DateTime.UtcNow.Year;

        // No transaction here — the in-memory database does not support them.
        // Get the row (or create it), +1, save.
        var seq = await _db.FIR_Number_Seq
            .SingleOrDefaultAsync(s => s.Year == year);
        if (seq == null)
        {
            seq = new FIRNumberSeq { Year = year, LastNumber = 0 };
            _db.FIR_Number_Seq.Add(seq);
        }
        seq.LastNumber++;
        await _db.SaveChangesAsync();

        return $"FIR/{year}/{seq.LastNumber:D4}";
    }
}
