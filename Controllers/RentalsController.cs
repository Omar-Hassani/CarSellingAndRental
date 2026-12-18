using System.Text.RegularExpressions;
using CarSellingAndRental.Data;
using CarSellingAndRental.Helpers;
using CarSellingAndRental.Models;
using CarSellingAndRental.Services.Payments;
using CarSellingAndRental.Services.Rentals;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Controllers;

[Authorize]
public class RentalsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IStringLocalizer<SharedResource> _l;
    private readonly RentalWorkflow _workflow;

    public RentalsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IStringLocalizer<SharedResource> localizer,
        RentalWorkflow workflow)
    {
        _db = db;
        _userManager = userManager;
        _l = localizer;
        _workflow = workflow;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        var rentals = await _db.Rentals
            .Include(r => r.Car)
            .Include(r => r.Payment)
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

        var user = await _userManager.GetUserAsync(User);
        ViewBag.BookedRanges = await _workflow.ActiveBookingsAsync(carId);
        return View(new RentalCreateViewModel { CarId = carId, Car = car, CardHolder = user?.FullName ?? string.Empty });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RentalCreateViewModel model, CancellationToken ct)
    {
        var car = await GetRentableCar(model.CarId);
        if (car is null) return NotFound();
        model.Car = car;

        var start = model.StartDate.Date;
        var end = model.EndDate.Date;

        if (start < DateTime.Today)
            ModelState.AddModelError(nameof(model.StartDate), _l["Pick-up date cannot be in the past."].Value);
        if (end <= start)
            ModelState.AddModelError(nameof(model.EndDate), _l["Return date must be after the pick-up date."].Value);
        if ((end - start).Days > RentalWorkflow.MaxRentalDays)
            ModelState.AddModelError(nameof(model.EndDate), _l["Rentals are limited to {0} days.", RentalWorkflow.MaxRentalDays].Value);

        if (ModelState.IsValid)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user is null) return Challenge();
            var expiry = Regex.Match(WorkflowMessages.LatinDigits(model.Expiry), @"([0-9]{1,2})\s*/\s*([0-9]{2,4})");
            var card = new CardDetails(model.CardHolder, WorkflowMessages.LatinDigits(model.CardNumber),
                int.Parse(expiry.Groups[1].Value), int.Parse(expiry.Groups[2].Value), WorkflowMessages.LatinDigits(model.Cvc).Trim());

            var result = await _workflow.SubmitAsync(car, user, start, end, model.Notes, card, ct);
            if (result.Ok)
            {
                TempData["Success"] = _l["Your booking for the {0} was sent and a {1} deposit is held on your card. It is only charged if the booking is confirmed.",
                    car.Title, result.Rental!.Payment!.Amount.Money()].Value;
                return RedirectToAction(nameof(Receipt), new { id = result.Rental.Id });
            }
            ModelState.AddModelError(string.Empty, WorkflowMessages.Translate(_l, result.ErrorKey, result.ErrorArgs));
        }

        // The card number and CVC are never sent back to the page: the customer types them again.
        ModelState.Remove(nameof(model.CardNumber));
        ModelState.Remove(nameof(model.Cvc));
        model.CardNumber = model.Cvc = string.Empty;
        ViewBag.BookedRanges = await _workflow.ActiveBookingsAsync(car.Id);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var result = await _workflow.CancelAsync(id, _userManager.GetUserId(User)!);
        if (result.ErrorKey == "not_found") return NotFound();

        if (result.Ok)
            TempData["Success"] = result.Rental!.Payment is { } payment
                ? _l["Your booking was cancelled and the {0} deposit hold was released.", payment.Amount.Money()].Value
                : _l["Your booking has been cancelled."].Value;
        else
            TempData["Error"] = WorkflowMessages.Translate(_l, result.ErrorKey, result.ErrorArgs);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>The printable deposit receipt of a booking. Customers see their own; admins see all.</summary>
    public async Task<IActionResult> Receipt(int id)
    {
        var rental = await _db.Rentals
            .Include(r => r.Car).Include(r => r.User).Include(r => r.Payment)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (rental is null || (rental.UserId != _userManager.GetUserId(User) && !User.IsInRole(DbSeeder.AdminRole)))
            return NotFound();
        if (rental.Payment is null)
        {
            TempData["Error"] = _l["This booking was made before online payment existed, so it has no receipt."].Value;
            return RedirectToAction(nameof(Index));
        }

        return View("DepositReceipt", new DepositReceiptViewModel
        {
            Payment = rental.Payment,
            Reference = _l["Booking #{0}", rental.Id].Value,
            StatusText = _l.For(rental.Status),
            StatusBadge = rental.Status.BadgeClass(),
            CustomerName = rental.User?.FullName,
            CustomerEmail = rental.User?.Email,
            CarTitle = rental.Car?.Title ?? "",
            ExtraRows =
            {
                (_l["Dates"].Value, $"{rental.StartDate.LongDate()} – {rental.EndDate.LongDate()} ({(rental.Days == 1 ? _l["1 day"] : _l["{0} days", rental.Days])})"),
            },
            PriceLabel = _l["Rental total"].Value,
            Price = rental.TotalPrice,
            RestLabel = _l["Paid at pick-up"].Value,
            BackController = "Rentals",
            BackLabel = _l["My Rentals"].Value,
        });
    }

    private Task<Car?> GetRentableCar(int carId) =>
        _db.Cars.FirstOrDefaultAsync(c => c.Id == carId && c.IsAvailable && c.ListingType != ListingType.Sale && c.DailyRate != null);
}
