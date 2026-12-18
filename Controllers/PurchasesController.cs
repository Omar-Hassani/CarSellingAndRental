using System.Text.RegularExpressions;
using CarSellingAndRental.Data;
using CarSellingAndRental.Helpers;
using CarSellingAndRental.Models;
using CarSellingAndRental.Services.Payments;
using CarSellingAndRental.Services.Purchases;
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
    private readonly PurchaseWorkflow _workflow;

    public PurchasesController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IStringLocalizer<SharedResource> localizer,
        PurchaseWorkflow workflow)
    {
        _db = db;
        _userManager = userManager;
        _l = localizer;
        _workflow = workflow;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        var requests = await _db.PurchaseRequests
            .Include(p => p.Car)
            .Include(p => p.Payment)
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
        var model = new PurchaseCreateViewModel
        {
            CarId = carId,
            Car = car,
            Phone = user?.PhoneNumber ?? string.Empty,
            CardHolder = user?.FullName ?? string.Empty,
        };
        await ExplainIfBooked(car);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PurchaseCreateViewModel model, CancellationToken ct)
    {
        var car = await GetSellableCar(model.CarId);
        if (car is null) return NotFound();
        model.Car = car;

        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        var hasOpenRequest = await _db.PurchaseRequests.AnyAsync(p =>
            p.CarId == car.Id && p.UserId == user.Id &&
            (p.Status == PurchaseStatus.Pending || p.Status == PurchaseStatus.Accepted), ct);
        if (hasOpenRequest)
            ModelState.AddModelError(string.Empty, _l["You already have an open request for this car."].Value);

        if (ModelState.IsValid)
        {
            // Arabic keyboards type ٠-٩; the gateway and int.Parse need 0-9.
            var expiry = Regex.Match(WorkflowMessages.LatinDigits(model.Expiry), @"([0-9]{1,2})\s*/\s*([0-9]{2,4})");
            var card = new CardDetails(model.CardHolder, WorkflowMessages.LatinDigits(model.CardNumber), int.Parse(expiry.Groups[1].Value), int.Parse(expiry.Groups[2].Value), WorkflowMessages.LatinDigits(model.Cvc).Trim());
            var result = await _workflow.SubmitAsync(car, user, model.Phone, model.Message, card, ct);
            if (result.Ok)
            {
                TempData["Success"] = _l["Your purchase request for the {0} was sent and a {1} deposit is held on your card. It is only charged if the request is accepted.",
                    car.Title, result.Request!.Payment!.Amount.Money()].Value;
                return RedirectToAction(nameof(Receipt), new { id = result.Request.Id });
            }
            ModelState.AddModelError(string.Empty, Message(result));
        }

        // The card number and CVC are never sent back to the page: the customer types them again.
        ModelState.Remove(nameof(model.CardNumber));
        ModelState.Remove(nameof(model.Cvc));
        model.CardNumber = model.Cvc = string.Empty;
        await ExplainIfBooked(car);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(int id)
    {
        var result = await _workflow.WithdrawAsync(id, _userManager.GetUserId(User)!);
        if (result.ErrorKey == "not_found") return NotFound();

        if (result.Ok)
            TempData["Success"] = result.Request!.Payment is { } payment
                ? _l["Your request was withdrawn and the {0} deposit hold was released.", payment.Amount.Money()].Value
                : _l["Your request was withdrawn."].Value;
        else
            TempData["Error"] = Message(result);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>The printable deposit receipt. Customers see their own; admins see all.</summary>
    public async Task<IActionResult> Receipt(int id)
    {
        var request = await _db.PurchaseRequests
            .Include(p => p.Car).Include(p => p.User).Include(p => p.Payment)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (request is null || (request.UserId != _userManager.GetUserId(User) && !User.IsInRole(DbSeeder.AdminRole)))
            return NotFound();
        if (request.Payment is null)
        {
            TempData["Error"] = _l["This request was sent before online payment existed, so it has no receipt."].Value;
            return RedirectToAction(nameof(Index));
        }
        return View("DepositReceipt", new DepositReceiptViewModel
        {
            Payment = request.Payment,
            Reference = _l["Request #{0}", request.Id].Value,
            StatusText = _l.For(request.Status),
            StatusBadge = request.Status.BadgeClass(),
            CustomerName = request.User?.FullName,
            CustomerEmail = request.User?.Email,
            CarTitle = request.Car?.Title ?? "",
            PriceLabel = _l["Sale Price"].Value,
            Price = request.OfferPrice,
            RestLabel = _l["Paid at delivery"].Value,
            BackController = "Purchases",
            BackLabel = _l["My Purchases"].Value,
        });
    }

    // Shows why a booked car can't be bought yet (rented out, or picked up within 12 hours).
    private async Task ExplainIfBooked(Car car)
    {
        if (await _workflow.FindBlockingRentalAsync(car.Id) is { } booking)
        {
            var (key, until) = PurchaseWorkflow.BlockedMessage(booking);
            ViewData["Blocked"] = _l[key, until.LongDate()].Value;
        }
    }

    private string Message(WorkflowResult result) => WorkflowMessages.Translate(_l, result.ErrorKey, result.ErrorArgs);

    private Task<Car?> GetSellableCar(int carId) =>
        _db.Cars.FirstOrDefaultAsync(c => c.Id == carId && c.IsAvailable && c.ListingType != ListingType.Rent && c.Price != null);
}
