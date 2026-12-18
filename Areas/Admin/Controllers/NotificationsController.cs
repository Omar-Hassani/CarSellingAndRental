using CarSellingAndRental.Services.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace CarSellingAndRental.Areas.Admin.Controllers;

/// <summary>The admins' bell: notifications with no user (shared by all admins).</summary>
public class NotificationsController : AdminControllerBase
{
    private readonly NotificationService _notifications;

    public NotificationsController(NotificationService notifications) => _notifications = notifications;

    public IActionResult Index() => View(_notifications.For(null).OrderByDescending(n => n.CreatedAt).Take(100).ToList());

    public async Task<IActionResult> Open(int id)
    {
        var n = await _notifications.OpenAsync(id, null);
        return n is null ? NotFound() : LocalRedirect(NotificationService.SafeLink(n.Link));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(string? returnUrl)
    {
        await _notifications.MarkAllReadAsync(null);
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action(nameof(Index))!);
    }
}
