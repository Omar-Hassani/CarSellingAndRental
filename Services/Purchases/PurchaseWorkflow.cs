using System.Globalization;
using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using CarSellingAndRental.Services.Notifications;
using CarSellingAndRental.Services.Payments;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Services.Purchases;

/// <summary>An outcome with an English message key (and its values) for the controller to translate.</summary>
public record WorkflowResult(bool Ok, string? ErrorKey = null, object[]? ErrorArgs = null, PurchaseRequest? Request = null)
{
    public static WorkflowResult Fail(string key, params object[] args) => new(false, key, args);
}

/// <summary>
/// The rules of buying a car online:
/// <list type="bullet">
/// <item>Sending a request holds a 10% deposit on the customer's card; nothing is charged yet.</item>
/// <item>Accepting it charges the deposit, hides the car from the website, closes the other requests for the car
///       (releasing their holds) and cancels its upcoming rental bookings. Everyone affected gets a notification.</item>
/// <item>Declining or withdrawing a request releases the hold; cancelling an approval refunds the deposit and puts
///       the car back on the website.</item>
/// <item>A car can't be bought while it is rented out, or when its renter picks it up within the next 12 hours.</item>
/// </list>
/// </summary>
public class PurchaseWorkflow
{
    public const decimal DepositRate = DepositService.Rate;
    public static readonly TimeSpan PickupWindow = TimeSpan.FromHours(12);

    private readonly ApplicationDbContext _db;
    private readonly DepositService _deposits;
    private readonly NotificationService _notifications;
    private readonly ILogger<PurchaseWorkflow> _logger;

    public PurchaseWorkflow(ApplicationDbContext db, DepositService deposits, NotificationService notifications, ILogger<PurchaseWorkflow> logger)
    {
        _db = db;
        _deposits = deposits;
        _notifications = notifications;
        _logger = logger;
    }

    public static decimal DepositFor(decimal price) => DepositService.For(price);

    /// <summary>"$2,750" - the same in both languages, so it can be stored inside a notification.</summary>
    public static string Usd(decimal amount) => amount.ToString("$#,0.##", CultureInfo.InvariantCulture);

    internal static string Day(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static string NameOf(ApplicationUser? user) =>
        string.IsNullOrWhiteSpace(user?.FullName) ? user?.Email ?? "?" : user.FullName;

    /// <summary>
    /// The booking that stops the car from being sold now: the car is rented out today, or its renter picks it up
    /// within the next 12 hours. Later bookings don't block a sale; they are cancelled when the sale is accepted.
    /// </summary>
    public Task<Rental?> FindBlockingRentalAsync(int carId)
    {
        var now = DateTime.Now;
        var pickupLimit = now.Add(PickupWindow);
        var today = now.Date;
        return _db.Rentals
            .Where(r => r.CarId == carId && (r.Status == RentalStatus.Pending || r.Status == RentalStatus.Confirmed || r.Status == RentalStatus.Completed) &&
                        r.StartDate <= pickupLimit && r.EndDate >= today)
            .OrderByDescending(r => r.EndDate)
            .FirstOrDefaultAsync();
    }

    /// <summary>The message explaining why a booked car can't be bought yet, with the day it becomes available.</summary>
    public static (string Key, DateTime AvailableAfter) BlockedMessage(Rental rental) =>
        rental.StartDate <= DateTime.Now
            ? ("This car is currently rented out until {0}, so it can't be bought right now. It will be ready for sale again once the booking ends.", rental.EndDate)
            : ("This car is booked and its renter picks it up within the next 12 hours, so it can't be bought right now. It will be ready for sale again once the booking ends on {0}.", rental.EndDate);

    /// <summary>Holds the deposit on the card and saves the request. The card itself is never stored.</summary>
    public async Task<WorkflowResult> SubmitAsync(Car car, ApplicationUser user, string phone, string? message, CardDetails card, CancellationToken ct)
    {
        if (await FindBlockingRentalAsync(car.Id) is { } blocking)
        {
            var (key, until) = BlockedMessage(blocking);
            return WorkflowResult.Fail(key, until);
        }

        var price = car.Price!.Value;
        var deposit = DepositFor(price);
        var (payment, error) = await _deposits.HoldAsync<Payment>(card, deposit, $"CarHub deposit - {car.Title}", ct);
        if (payment is null) return WorkflowResult.Fail("payment:" + error);

        var request = new PurchaseRequest
        {
            CarId = car.Id,
            UserId = user.Id,
            OfferPrice = price,
            Phone = phone,
            Message = message,
            Payment = payment,
        };
        _db.PurchaseRequests.Add(request);

        try
        {
            await _db.SaveChangesAsync(ct);
            // Notifications point to the request, so they are added once it has an id.
            _notifications.AddForAdmins(
                "{0} sent a purchase request for the {1} and paid a {2} deposit (held on the card until you decide).",
                "bi-bag-plus", $"/Admin/Purchases#request-{request.Id}", NameOf(user), car.Title, Usd(deposit));
            _notifications.AddForUser(user.Id,
                "Your purchase request for the {0} was sent. A {1} deposit is held on your card ending in {2}; it is only charged if the request is accepted.",
                "bi-hourglass-split", $"/Purchases/Receipt/{request.Id}", car.Title, Usd(deposit), request.Payment.CardLast4);
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            // Never leave money held for a request that wasn't saved.
            if (request.Id == 0) await _deposits.VoidUnsavedAsync(payment);
            throw;
        }

        return new WorkflowResult(true, Request: request);
    }

    public async Task<WorkflowResult> WithdrawAsync(int requestId, string userId)
    {
        var request = await Load(requestId);
        if (request is null || request.UserId != userId) return WorkflowResult.Fail("not_found");
        if (request.Status != PurchaseStatus.Pending) return WorkflowResult.Fail("Only pending requests can be withdrawn.");

        request.Status = PurchaseStatus.Withdrawn;
        var released = await ReleaseAsync(request.Payment);
        _notifications.AddForAdmins(
            released ? "{0} withdrew the purchase request for the {1}. The {2} deposit hold was released." : "{0} withdrew the purchase request for the {1}.",
            "bi-bag-x", $"/Admin/Purchases#request-{request.Id}", NameOf(request.User), request.Car?.Title ?? "", Usd(request.Payment?.Amount ?? 0));
        await _db.SaveChangesAsync();
        return new WorkflowResult(true, Request: request);
    }

    /// <summary>An admin's decision on a request.</summary>
    public async Task<WorkflowResult> ChangeStatusAsync(int requestId, PurchaseStatus to)
    {
        var request = await Load(requestId);
        if (request is null) return WorkflowResult.Fail("not_found");
        var from = request.Status;
        if (from == to) return new WorkflowResult(true, Request: request);

        var result = (from, to) switch
        {
            (PurchaseStatus.Pending, PurchaseStatus.Accepted) => await AcceptAsync(request),
            (PurchaseStatus.Pending, PurchaseStatus.Rejected) => await DeclineAsync(request),
            (PurchaseStatus.Accepted, PurchaseStatus.Completed) => Complete(request),
            (PurchaseStatus.Accepted, PurchaseStatus.Rejected) => await CancelApprovalAsync(request),
            // The customer received the car and paid the rest: nothing can undo that from the website.
            (PurchaseStatus.Completed, _) => WorkflowResult.Fail("A completed sale is final: the customer received the car and paid in full, so it can't be cancelled or changed."),
            _ => WorkflowResult.Fail("This status change isn't allowed."),
        };
        if (result.Ok) await _db.SaveChangesAsync();
        return result with { Request = request };
    }

    private async Task<WorkflowResult> AcceptAsync(PurchaseRequest request)
    {
        var car = request.Car!;
        if (await _db.PurchaseRequests.AnyAsync(p => p.CarId == car.Id && p.Id != request.Id &&
                (p.Status == PurchaseStatus.Accepted || p.Status == PurchaseStatus.Completed)))
            return WorkflowResult.Fail("Another purchase request for this car was already accepted.");

        if (await FindBlockingRentalAsync(car.Id) is { } blocking)
            return WorkflowResult.Fail("The {0} can't be sold yet: it is booked for rental until {1}, and its renter has it or picks it up within 12 hours. Try again after the booking ends.",
                car.Title, blocking.EndDate);

        // Charge the deposit that was held when the request was sent.
        var (charged, chargeError) = await _deposits.CaptureAsync(request.Payment);
        if (!charged) return WorkflowResult.Fail("The deposit could not be charged ({0}). The request was not accepted.", chargeError ?? "");

        request.Status = PurchaseStatus.Accepted;
        car.IsAvailable = false; // off the website: catalog, home page, smart search and assistant all show available cars only

        _notifications.AddForUser(request.UserId,
            "Your purchase request for the {0} was accepted! The {1} deposit has been charged. A sales advisor will contact you to complete the sale.",
            "bi-check-circle", $"/Purchases/Receipt/{request.Id}", car.Title, Usd(request.Payment?.Amount ?? 0));

        // The other buyers: close their requests and release their holds.
        var others = await _db.PurchaseRequests.Include(p => p.Payment)
            .Where(p => p.CarId == car.Id && p.Id != request.Id && p.Status == PurchaseStatus.Pending)
            .ToListAsync();
        foreach (var other in others)
        {
            other.Status = PurchaseStatus.Rejected;
            var released = await ReleaseAsync(other.Payment);
            _notifications.AddForUser(other.UserId,
                released ? "The {0} was sold to another buyer, so your purchase request was closed. The {1} deposit hold was released back to your card."
                         : "The {0} was sold to another buyer, so your purchase request was closed.",
                "bi-info-circle", $"/Purchases/Receipt/{other.Id}", car.Title, Usd(other.Payment?.Amount ?? 0));
        }

        // Upcoming rental bookings of the sold car are cancelled and their renters told why.
        var today = DateTime.Today;
        var bookings = await _db.Rentals.Include(r => r.Payment)
            .Where(r => r.CarId == car.Id && (r.Status == RentalStatus.Pending || r.Status == RentalStatus.Confirmed) && r.EndDate >= today)
            .ToListAsync();
        foreach (var booking in bookings)
        {
            booking.Status = RentalStatus.Cancelled;
            var returned = await _deposits.ReleaseAsync(booking.Payment);
            _notifications.AddForUser(booking.UserId,
                returned ? "The {0} you booked from {1} to {2} has been sold, so your booking was cancelled and your {3} deposit was returned to your card. Please choose another car to rent."
                         : "The {0} you booked from {1} to {2} has been sold, so your booking was cancelled. You weren't charged anything. Please choose another car to rent.",
                "bi-calendar-x", "/Rentals", car.Title, Day(booking.StartDate), Day(booking.EndDate), Usd(booking.Payment?.Amount ?? 0));
        }

        _logger.LogInformation("Purchase request {Id} accepted: car {CarId} hidden, {Others} other requests closed, {Bookings} bookings cancelled",
            request.Id, car.Id, others.Count, bookings.Count);
        return new WorkflowResult(true);
    }

    private async Task<WorkflowResult> DeclineAsync(PurchaseRequest request)
    {
        request.Status = PurchaseStatus.Rejected;
        var released = await ReleaseAsync(request.Payment);
        _notifications.AddForUser(request.UserId,
            released ? "Your purchase request for the {0} was declined. The {1} deposit hold was released back to your card; nothing was charged."
                     : "Your purchase request for the {0} was declined.",
            "bi-x-circle", $"/Purchases/Receipt/{request.Id}", request.Car?.Title ?? "", Usd(request.Payment?.Amount ?? 0));
        return new WorkflowResult(true);
    }

    private WorkflowResult Complete(PurchaseRequest request)
    {
        request.Status = PurchaseStatus.Completed;
        if (request.Car is not null) request.Car.IsAvailable = false;
        _notifications.AddForUser(request.UserId,
            "Your purchase of the {0} is complete. Thank you for buying with CarHub!",
            "bi-trophy", $"/Purchases/Receipt/{request.Id}", request.Car?.Title ?? "");
        return new WorkflowResult(true);
    }

    /// <summary>Undoes an approval: the deposit is refunded and the car goes back on the website.</summary>
    private async Task<WorkflowResult> CancelApprovalAsync(PurchaseRequest request)
    {
        request.Status = PurchaseStatus.Rejected;
        var refunded = await ReleaseAsync(request.Payment);

        var car = request.Car!;
        var stillSold = await _db.PurchaseRequests.AnyAsync(p => p.CarId == car.Id && p.Id != request.Id &&
            (p.Status == PurchaseStatus.Accepted || p.Status == PurchaseStatus.Completed));
        if (!stillSold) car.IsAvailable = true;

        _notifications.AddForUser(request.UserId,
            refunded ? "The approval of your purchase request for the {0} was cancelled. The {1} deposit was refunded to your card."
                     : "The approval of your purchase request for the {0} was cancelled.",
            "bi-arrow-counterclockwise", $"/Purchases/Receipt/{request.Id}", car.Title, Usd(request.Payment?.Amount ?? 0));
        return new WorkflowResult(true);
    }

    private Task<bool> ReleaseAsync(Payment? payment) => _deposits.ReleaseAsync(payment);

    /// <summary>
    /// The purchase request that keeps the car off the website: an accepted one (sold, waiting for delivery) or a
    /// completed one (delivered). Such a car can't be shown again by hand from the cars page.
    /// </summary>
    public Task<PurchaseRequest?> FindSaleAsync(int carId) =>
        _db.PurchaseRequests.Where(p => p.CarId == carId && (p.Status == PurchaseStatus.Accepted || p.Status == PurchaseStatus.Completed))
            .OrderByDescending(p => p.Status == PurchaseStatus.Completed).FirstOrDefaultAsync();

    /// <summary>Why a sold car can't be shown again, as a message key with the car's name as {0}.</summary>
    public static string SaleBlocksShowingKey(PurchaseRequest sale) => sale.Status == PurchaseStatus.Completed
        ? "The {0} has been sold and delivered, so it can't be shown on the website again."
        : "The {0} has an accepted purchase request. To show it on the website again, cancel the approval from Purchase Requests.";

    private Task<PurchaseRequest?> Load(int id) =>
        _db.PurchaseRequests.Include(p => p.Car).Include(p => p.User).Include(p => p.Payment).FirstOrDefaultAsync(p => p.Id == id);
}
