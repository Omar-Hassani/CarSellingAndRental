using CarSellingAndRental.Data;
using CarSellingAndRental.Helpers;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class PurchasesController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IStringLocalizer<SharedResource> _l;

    public PurchasesController(ApplicationDbContext db, IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _l = localizer;
    }

    public async Task<IActionResult> Index(PurchaseStatus? status)
    {
        var query = _db.PurchaseRequests.Include(p => p.Car).Include(p => p.User).AsQueryable();
        if (status.HasValue) query = query.Where(p => p.Status == status);

        ViewData["Status"] = status;
        return View(await query.OrderByDescending(p => p.CreatedAt).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, PurchaseStatus status)
    {
        var request = await _db.PurchaseRequests.Include(p => p.Car).FirstOrDefaultAsync(p => p.Id == id);
        if (request is null) return NotFound();

        request.Status = status;

        // A completed sale takes the car off the market and closes competing offers.
        if (status == PurchaseStatus.Completed && request.Car is not null)
        {
            request.Car.IsAvailable = false;
            var others = await _db.PurchaseRequests
                .Where(p => p.CarId == request.CarId && p.Id != id && p.Status == PurchaseStatus.Pending)
                .ToListAsync();
            others.ForEach(p => p.Status = PurchaseStatus.Rejected);
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = _l["Request #{0} marked as {1}.", request.Id, _l.For(status)].Value;
        return RedirectToAction(nameof(Index));
    }
}
