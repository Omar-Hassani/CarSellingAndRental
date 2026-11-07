using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class PurchasesController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;

    public PurchasesController(ApplicationDbContext db)
    {
        _db = db;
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
        TempData["Success"] = $"Request #{request.Id} marked as {status}.";
        return RedirectToAction(nameof(Index));
    }
}
