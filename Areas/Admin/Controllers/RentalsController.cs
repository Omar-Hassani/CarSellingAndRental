using CarSellingAndRental.Data;
using CarSellingAndRental.Helpers;
using CarSellingAndRental.Models;
using CarSellingAndRental.Services.Rentals;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class RentalsController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IStringLocalizer<SharedResource> _l;
    private readonly RentalWorkflow _workflow;

    public RentalsController(ApplicationDbContext db, IStringLocalizer<SharedResource> localizer, RentalWorkflow workflow)
    {
        _db = db;
        _l = localizer;
        _workflow = workflow;
    }

    public async Task<IActionResult> Index(RentalStatus? status)
    {
        var query = _db.Rentals.Include(r => r.Car).Include(r => r.User).Include(r => r.Payment).AsQueryable();
        if (status.HasValue) query = query.Where(r => r.Status == status);

        ViewData["Status"] = status;
        return View(await query.OrderByDescending(r => r.CreatedAt).ToListAsync());
    }

    /// <summary>
    /// Confirm (charges the deposit), decline (releases the hold), hand over the car (final), or cancel a
    /// confirmation (refunds the deposit). The car itself stays on the website.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, RentalStatus status)
    {
        var result = await _workflow.ChangeStatusAsync(id, status);
        if (result.ErrorKey == "not_found") return NotFound();

        if (result.Ok)
            TempData["Success"] = _l["Booking #{0} marked as {1}.", id, _l.For(status)].Value;
        else
            TempData["Error"] = WorkflowMessages.Translate(_l, result.ErrorKey, result.ErrorArgs);
        return RedirectToAction(nameof(Index));
    }
}
