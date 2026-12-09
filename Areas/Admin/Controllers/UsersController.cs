using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class UsersController : AdminControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IStringLocalizer<SharedResource> _l;

    public UsersController(UserManager<ApplicationUser> userManager, IStringLocalizer<SharedResource> localizer)
    {
        _userManager = userManager;
        _l = localizer;
    }

    public async Task<IActionResult> Index()
    {
        var users = await _userManager.Users.OrderByDescending(u => u.JoinedAt).ToListAsync();
        var admins = (await _userManager.GetUsersInRoleAsync(DbSeeder.AdminRole)).Select(u => u.Id).ToHashSet();
        ViewBag.AdminIds = admins;
        ViewBag.CurrentUserId = _userManager.GetUserId(User);
        return View(users);
    }

    // Switches a user between Customer and Administrator.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleRole(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        if (user.Id == _userManager.GetUserId(User))
        {
            TempData["Error"] = _l["You cannot change your own role."].Value;
            return RedirectToAction(nameof(Index));
        }

        IdentityResult result;
        bool nowAdmin;
        if (await _userManager.IsInRoleAsync(user, DbSeeder.AdminRole))
        {
            if (await IsLastAdminAsync())
            {
                TempData["Error"] = _l["The site needs at least one administrator."].Value;
                return RedirectToAction(nameof(Index));
            }
            result = await _userManager.RemoveFromRoleAsync(user, DbSeeder.AdminRole);
            if (result.Succeeded && !await _userManager.IsInRoleAsync(user, DbSeeder.CustomerRole))
                result = await _userManager.AddToRoleAsync(user, DbSeeder.CustomerRole);
            nowAdmin = false;
        }
        else
        {
            result = await _userManager.AddToRoleAsync(user, DbSeeder.AdminRole);
            if (result.Succeeded && await _userManager.IsInRoleAsync(user, DbSeeder.CustomerRole))
                result = await _userManager.RemoveFromRoleAsync(user, DbSeeder.CustomerRole);
            nowAdmin = true;
        }

        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(" ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }

        // Signs the user out of their other sessions so the new role takes effect right away.
        await _userManager.UpdateSecurityStampAsync(user);
        TempData["Success"] = nowAdmin
            ? _l["{0} is now an administrator.", DisplayName(user)].Value
            : _l["{0} is now a customer.", DisplayName(user)].Value;
        return RedirectToAction(nameof(Index));
    }

    // Deletes a user; their rentals and purchase requests are removed with them (cascade).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        if (user.Id == _userManager.GetUserId(User))
        {
            TempData["Error"] = _l["You cannot delete your own account."].Value;
            return RedirectToAction(nameof(Index));
        }

        if (await _userManager.IsInRoleAsync(user, DbSeeder.AdminRole) && await IsLastAdminAsync())
        {
            TempData["Error"] = _l["The site needs at least one administrator."].Value;
            return RedirectToAction(nameof(Index));
        }

        var result = await _userManager.DeleteAsync(user);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? _l["User {0} has been deleted.", DisplayName(user)].Value
            : string.Join(" ", result.Errors.Select(e => e.Description));
        return RedirectToAction(nameof(Index));
    }

    private static string DisplayName(ApplicationUser u) =>
        string.IsNullOrWhiteSpace(u.FullName) ? u.Email ?? u.UserName ?? "" : u.FullName;

    private async Task<bool> IsLastAdminAsync() =>
        (await _userManager.GetUsersInRoleAsync(DbSeeder.AdminRole)).Count <= 1;
}
