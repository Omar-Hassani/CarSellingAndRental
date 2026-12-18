using CarSellingAndRental.Data;
using CarSellingAndRental.Helpers;
using CarSellingAndRental.Models;
using CarSellingAndRental.Services.Purchases;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class PurchasesController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IStringLocalizer<SharedResource> _l;
    private readonly PurchaseWorkflow _workflow;

    public PurchasesController(ApplicationDbContext db, IStringLocalizer<SharedResource> localizer, PurchaseWorkflow workflow)
    {
        _db = db;
        _l = localizer;
        _workflow = workflow;
    }

    public async Task<IActionResult> Index(PurchaseStatus? status)
    {
        var query = _db.PurchaseRequests.Include(p => p.Car).Include(p => p.User).Include(p => p.Payment).AsQueryable();
        if (status.HasValue) query = query.Where(p => p.Status == status);

        ViewData["Status"] = status;
        return View(await query.OrderByDescending(p => p.CreatedAt).ToListAsync());
    }

    /// <summary>
    /// Accept (charges the deposit, hides the car, closes other requests, cancels upcoming bookings), decline
    /// (releases the hold), complete, or cancel an approval (refunds the deposit, shows the car again).
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, PurchaseStatus status)
    {
        var result = await _workflow.ChangeStatusAsync(id, status);
        if (result.ErrorKey == "not_found") return NotFound();

        if (result.Ok)
            TempData["Success"] = _l["Request #{0} marked as {1}.", id, _l.For(status)].Value;
        else
            TempData["Error"] = _l[result.ErrorKey!, (result.ErrorArgs ?? Array.Empty<object>()).Select(a => a is DateTime d ? d.LongDate() : a).ToArray()].Value;
        return RedirectToAction(nameof(Index));
    }
}
