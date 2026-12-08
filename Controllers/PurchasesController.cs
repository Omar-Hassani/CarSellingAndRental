using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Controllers;

[Authorize]
public class PurchasesController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IStringLocalizer<SharedResource> _l;

    public PurchasesController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _userManager = userManager;
        _l = localizer;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        var requests = await _db.PurchaseRequests
            .Include(p => p.Car)
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
        return View(requests);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int carId)
    {
        var car = await GetSellableCar(carId);
        if (car is null) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        return View(new PurchaseCreateViewModel
        {
            CarId = carId,
            Car = car,
            OfferPrice = car.Price!.Value,
            Phone = user?.PhoneNumber ?? string.Empty
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PurchaseCreateViewModel model)
    {
        var car = await GetSellableCar(model.CarId);
        if (car is null) return NotFound();
        model.Car = car;

        // The buyer can't choose the price: it is always the car's sale price from the database,
        // whatever the browser sends.
        model.OfferPrice = car.Price!.Value;
        ModelState.Remove(nameof(model.OfferPrice));

        var userId = _userManager.GetUserId(User)!;
        var hasOpenRequest = await _db.PurchaseRequests.AnyAsync(p =>
            p.CarId == car.Id && p.UserId == userId &&
            (p.Status == PurchaseStatus.Pending || p.Status == PurchaseStatus.Accepted));
        if (hasOpenRequest)
            ModelState.AddModelError(string.Empty, _l["You already have an open request for this car."].Value);

        if (!ModelState.IsValid) return View(model);

        _db.PurchaseRequests.Add(new PurchaseRequest
        {
            CarId = car.Id,
            UserId = userId,
            OfferPrice = model.OfferPrice,
            Phone = model.Phone,
            Message = model.Message
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = _l["Your purchase request for the {0} was sent. A sales advisor will contact you soon.", car.Title].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(int id)
    {
        var userId = _userManager.GetUserId(User);
        var request = await _db.PurchaseRequests.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId);
        if (request is null) return NotFound();

        if (request.Status == PurchaseStatus.Pending)
        {
            _db.PurchaseRequests.Remove(request);
            await _db.SaveChangesAsync();
            TempData["Success"] = _l["Your request was withdrawn."].Value;
        }
        else
        {
            TempData["Error"] = _l["Only pending requests can be withdrawn."].Value;
        }
        return RedirectToAction(nameof(Index));
    }

    private Task<Car?> GetSellableCar(int carId) =>
        _db.Cars.FirstOrDefaultAsync(c => c.Id == carId && c.IsAvailable && c.ListingType != ListingType.Rent && c.Price != null);
}
