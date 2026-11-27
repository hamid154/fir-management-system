// NotificationService — create in-app notifications for users.
// Callers pass the target user id, a short title, a message and an optional
// link (e.g. "/Complaints/Details/3"). The navbar bell shows the unread count.
using FIRManagementSystem.Models;

namespace FIRManagementSystem.Services;

public class NotificationService
{
    private readonly ApplicationDbContext _db;

    public NotificationService(ApplicationDbContext db) => _db = db;

    public async Task CreateAsync(int userId, string title, string message, string link = "")
    {
        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            Link = link ?? "",
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }

    public async Task<int> GetUnreadCountAsync(int userId)
        => await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
            .CountAsync(_db.Notifications.Where(n => n.UserId == userId && !n.IsRead));
}
