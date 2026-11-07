using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class DashboardController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;

    public DashboardController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var model = new AdminDashboardViewModel
        {
            TotalCars = await _db.Cars.CountAsync(),
            AvailableCars = await _db.Cars.CountAsync(c => c.IsAvailable),
            TotalUsers = await _db.Users.CountAsync(),
            PendingRentals = await _db.Rentals.CountAsync(r => r.Status == RentalStatus.Pending),
            PendingPurchases = await _db.PurchaseRequests.CountAsync(p => p.Status == PurchaseStatus.Pending),
            UnreadMessages = await _db.ContactMessages.CountAsync(m => !m.IsRead),
            RentalRevenue = await _db.Rentals
                .Where(r => r.Status == RentalStatus.Confirmed || r.Status == RentalStatus.Completed)
                .SumAsync(r => r.TotalPrice),
            SalesRevenue = await _db.PurchaseRequests
                .Where(p => p.Status == PurchaseStatus.Completed)
                .SumAsync(p => p.OfferPrice),
            RecentRentals = await _db.Rentals.Include(r => r.Car).Include(r => r.User)
                .OrderByDescending(r => r.CreatedAt).Take(5).ToListAsync(),
            RecentPurchases = await _db.PurchaseRequests.Include(p => p.Car).Include(p => p.User)
                .OrderByDescending(p => p.CreatedAt).Take(5).ToListAsync()
        };
        return View(model);
    }
}
