using CarSellingAndRental.Data;
using CarSellingAndRental.Helpers;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class RentalsController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IStringLocalizer<SharedResource> _l;

    public RentalsController(ApplicationDbContext db, IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _l = localizer;
    }

    public async Task<IActionResult> Index(RentalStatus? status)
    {
        var query = _db.Rentals.Include(r => r.Car).Include(r => r.User).AsQueryable();
        if (status.HasValue) query = query.Where(r => r.Status == status);

        ViewData["Status"] = status;
        return View(await query.OrderByDescending(r => r.CreatedAt).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, RentalStatus status)
    {
        var rental = await _db.Rentals.Include(r => r.Car).FirstOrDefaultAsync(r => r.Id == id);
        if (rental is null) return NotFound();

        if (status == RentalStatus.Confirmed)
        {
            var clash = await _db.Rentals.AnyAsync(r =>
                r.Id != id && r.CarId == rental.CarId && r.Status == RentalStatus.Confirmed &&
                r.StartDate < rental.EndDate && rental.StartDate < r.EndDate);
            if (clash)
            {
                TempData["Error"] = _l["Another confirmed booking overlaps these dates."].Value;
                return RedirectToAction(nameof(Index));
            }
        }

        rental.Status = status;
        await _db.SaveChangesAsync();
        TempData["Success"] = _l["Booking #{0} marked as {1}.", rental.Id, _l.For(status)].Value;
        return RedirectToAction(nameof(Index));
    }
}
