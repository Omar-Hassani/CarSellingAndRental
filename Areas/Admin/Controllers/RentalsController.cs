using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class RentalsController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;

    public RentalsController(ApplicationDbContext db)
    {
        _db = db;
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
                TempData["Error"] = "Another confirmed booking overlaps these dates.";
                return RedirectToAction(nameof(Index));
            }
        }

        rental.Status = status;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Booking #{rental.Id} marked as {status}.";
        return RedirectToAction(nameof(Index));
    }
}
