using CarSellingAndRental.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class MessagesController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IStringLocalizer<SharedResource> _l;

    public MessagesController(ApplicationDbContext db, IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _l = localizer;
    }

    public async Task<IActionResult> Index()
    {
        return View(await _db.ContactMessages.OrderBy(m => m.IsRead).ThenByDescending(m => m.CreatedAt).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id)
    {
        var message = await _db.ContactMessages.FindAsync(id);
        if (message is null) return NotFound();

        message.IsRead = true;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var message = await _db.ContactMessages.FindAsync(id);
        if (message is null) return NotFound();

        _db.ContactMessages.Remove(message);
        await _db.SaveChangesAsync();
        TempData["Success"] = _l["Message deleted."].Value;
        return RedirectToAction(nameof(Index));
    }
}
