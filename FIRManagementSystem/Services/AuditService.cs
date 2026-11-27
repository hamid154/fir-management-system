// AuditService — write audit log rows for staff actions.
// IP comes from HttpContext.Connection.RemoteIpAddress in the controller;
// the service only records what it is given, so it stays testable.
using FIRManagementSystem.Models;

namespace FIRManagementSystem.Services;

public class AuditService
{
    private readonly ApplicationDbContext _db;

    public AuditService(ApplicationDbContext db) => _db = db;

    public async Task LogAsync(int? userId, string action, string entityName,
        string entityId, string? ipAddress)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId ?? "",
            IPAddress = ipAddress ?? "",
            Timestamp = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }
}
