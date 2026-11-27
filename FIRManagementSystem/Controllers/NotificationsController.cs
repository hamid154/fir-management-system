// NotificationsController — the logged-in user's own notifications.
using System.Security.Claims;
using FIRManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FIRManagementSystem.Controllers;

[Authorize]
public class NotificationsController : Controller
{
    private readonly ApplicationDbContext _db;

    public NotificationsController(ApplicationDbContext db) => _db = db;

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // Own notifications, newest first
    public async Task<IActionResult> Index()
    {
        var list = await _db.Notifications
            .Where(n => n.UserId == CurrentUserId)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        var unread = await _db.Notifications
            .Where(n => n.UserId == CurrentUserId && !n.IsRead)
            .ToListAsync();
        foreach (var n in unread) n.IsRead = true;
        await _db.SaveChangesAsync();
        return RedirectToAction("Index");
    }

    // JSON unread count for the navbar bell badge
    [HttpGet]
    public async Task<IActionResult> UnreadCount()
    {
        int count = await _db.Notifications
            .CountAsync(n => n.UserId == CurrentUserId && !n.IsRead);
        return Json(new { count });
    }

    // JSON latest 5 notifications for the navbar bell dropdown
    [HttpGet]
    public async Task<IActionResult> Latest()
    {
        var list = await _db.Notifications
            .Where(n => n.UserId == CurrentUserId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(5)
            .Select(n => new { n.Title, n.Message, n.Link, n.IsRead,
                CreatedAt = n.CreatedAt.ToString("dd MMM yyyy, hh:mm tt") })
            .ToListAsync();
        return Json(list);
    }
}
