using CarSellingAndRental.Models;
using CarSellingAndRental.Services.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CarSellingAndRental.Controllers;

/// <summary>A customer's bell: updates about their purchase requests and bookings.</summary>
[Authorize]
public class NotificationsController : Controller
{
    private readonly NotificationService _notifications;
    private readonly UserManager<ApplicationUser> _userManager;

    public NotificationsController(NotificationService notifications, UserManager<ApplicationUser> userManager)
    {
        _notifications = notifications;
        _userManager = userManager;
    }

    public IActionResult Index() =>
        View(_notifications.For(_userManager.GetUserId(User)!).OrderByDescending(n => n.CreatedAt).Take(100).ToList());

    public async Task<IActionResult> Open(int id)
    {
        var n = await _notifications.OpenAsync(id, _userManager.GetUserId(User)!);
        return n is null ? NotFound() : LocalRedirect(NotificationService.SafeLink(n.Link));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(string? returnUrl)
    {
        await _notifications.MarkAllReadAsync(_userManager.GetUserId(User)!);
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action(nameof(Index))!);
    }
}
