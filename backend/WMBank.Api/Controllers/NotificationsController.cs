using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WMBank.Api.Data;
using WMBank.Api.DTOs;
using WMBank.Api.Models;

namespace WMBank.Api.Controllers;

[ApiController, Authorize(Roles = Roles.Customer), Route("api/notifications")]
public sealed class NotificationsController(ApplicationDbContext db, UserManager<ApplicationUser> users) : ControllerBase
{
    private IQueryable<Notification> Inbox()
    {
        var userId = users.GetUserId(User);
        return db.Notifications.Where(n => n.UserId == userId);
    }

    [HttpGet]
    public Task<NotificationDto[]> List() => Inbox().OrderByDescending(n => n.CreatedAtUtc)
        .Select(n => new NotificationDto(n.Id, n.RelatedApplicationId, n.Title, n.Message,
            n.NotificationType, n.CreatedAtUtc, n.ReadAtUtc)).ToArrayAsync();

    [HttpGet("unread-count")]
    public Task<int> Count() => Inbox().CountAsync(n => n.ReadAtUtc == null);

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id)
    {
        var notice = await Inbox().SingleOrDefaultAsync(n => n.Id == id);
        if (notice is null) return NotFound();
        notice.ReadAtUtc ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll()
    {
        await Inbox().Where(n => n.ReadAtUtc == null).ExecuteUpdateAsync(
            setters => setters.SetProperty(n => n.ReadAtUtc, DateTime.UtcNow));
        return NoContent();
    }
}
