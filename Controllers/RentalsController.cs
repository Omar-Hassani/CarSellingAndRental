using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Controllers;

[Authorize]
public class RentalsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public RentalsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        var rentals = await _db.Rentals
            .Include(r => r.Car)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
        return View(rentals);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int carId)
    {
        var car = await GetRentableCar(carId);
        if (car is null) return NotFound();

        ViewBag.BookedRanges = await BookedRanges(carId);
        return View(new RentalCreateViewModel { CarId = carId, Car = car });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RentalCreateViewModel model)
    {
        var car = await GetRentableCar(model.CarId);
        if (car is null) return NotFound();
        model.Car = car;

        var start = model.StartDate.Date;
        var end = model.EndDate.Date;

        if (start < DateTime.Today)
            ModelState.AddModelError(nameof(model.StartDate), "Pick-up date cannot be in the past.");
        if (end <= start)
            ModelState.AddModelError(nameof(model.EndDate), "Return date must be after the pick-up date.");
        if ((end - start).Days > 90)
            ModelState.AddModelError(nameof(model.EndDate), "Rentals are limited to 90 days.");

        if (ModelState.IsValid)
        {
            var overlaps = await _db.Rentals.AnyAsync(r =>
                r.CarId == car.Id &&
                (r.Status == RentalStatus.Pending || r.Status == RentalStatus.Confirmed) &&
                r.StartDate < end && start < r.EndDate);
            if (overlaps)
                ModelState.AddModelError(string.Empty, "Sorry, this car is already booked for some of those dates. Please choose different dates.");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.BookedRanges = await BookedRanges(car.Id);
            return View(model);
        }

        var rental = new Rental
        {
            CarId = car.Id,
            UserId = _userManager.GetUserId(User)!,
            StartDate = start,
            EndDate = end,
            Notes = model.Notes,
            TotalPrice = (end - start).Days * car.DailyRate!.Value,
            Status = RentalStatus.Pending
        };
        _db.Rentals.Add(rental);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Your booking for the {car.Title} has been submitted! We'll confirm it shortly.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = _userManager.GetUserId(User);
        var rental = await _db.Rentals.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);
        if (rental is null) return NotFound();

        if (rental.Status is RentalStatus.Pending or RentalStatus.Confirmed && rental.StartDate > DateTime.Today)
        {
            rental.Status = RentalStatus.Cancelled;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Your booking has been cancelled.";
        }
        else
        {
            TempData["Error"] = "This booking can no longer be cancelled.";
        }
        return RedirectToAction(nameof(Index));
    }

    private Task<Car?> GetRentableCar(int carId) =>
        _db.Cars.FirstOrDefaultAsync(c => c.Id == carId && c.IsAvailable && c.ListingType != ListingType.Sale && c.DailyRate != null);

    private Task<List<Rental>> BookedRanges(int carId) =>
        _db.Rentals
            .Where(r => r.CarId == carId && r.EndDate >= DateTime.Today &&
                        (r.Status == RentalStatus.Pending || r.Status == RentalStatus.Confirmed))
            .OrderBy(r => r.StartDate)
            .ToListAsync();
}
