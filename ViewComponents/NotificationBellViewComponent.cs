using CarSellingAndRental.Models;
using CarSellingAndRental.Services.Notifications;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.ViewComponents;

public record NotificationBellModel(bool ForAdmins, int Unread, List<Notification> Latest);

/// <summary>The bell in the top bar: the number of unread notifications and the latest few.</summary>
public class NotificationBellViewComponent : ViewComponent
{
    private readonly NotificationService _notifications;
    private readonly UserManager<ApplicationUser> _userManager;

    public NotificationBellViewComponent(NotificationService notifications, UserManager<ApplicationUser> userManager)
    {
        _notifications = notifications;
        _userManager = userManager;
    }

    /// <param name="forAdmins">true in the admin panel (the admins' shared notifications), false for the signed-in customer.</param>
    public async Task<IViewComponentResult> InvokeAsync(bool forAdmins)
    {
        var userId = forAdmins ? null : _userManager.GetUserId(HttpContext.User);
        if (!forAdmins && userId is null) return Content(string.Empty);

        var query = _notifications.For(userId);
        var unread = await query.CountAsync(n => !n.IsRead);
        var latest = await query.OrderByDescending(n => n.CreatedAt).Take(6).ToListAsync();
        return View(new NotificationBellModel(forAdmins, unread, latest));
    }
}
