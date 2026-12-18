using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using CarSellingAndRental.Services.Notifications;
using CarSellingAndRental.Services.Payments;
using CarSellingAndRental.Services.Purchases;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Services.Rentals;

/// <summary>An outcome with an English message key (and its values) for the controller to translate.</summary>
public record RentalResult(bool Ok, string? ErrorKey = null, object[]? ErrorArgs = null, Rental? Rental = null)
{
    public static RentalResult Fail(string key, params object[] args) => new(false, key, args);
}

/// <summary>
/// Rental bookings follow the same steps as purchase requests:
/// <list type="bullet">
/// <item>Booking holds a 10% deposit of the rental total on the customer's card; nothing is charged yet.</item>
/// <item>Confirming charges it; declining releases it; cancelling a confirmation refunds it.</item>
/// <item>When the customer picks up the car and pays the rest, the admin completes the booking: that is final.</item>
/// <item>Unlike a sale, the car stays on the website. Its booked dates can't be booked again; another customer is
///       told from which day the car is free.</item>
/// </list>
/// A booking blocks its dates while it is pending, confirmed or picked up (completed). The return day is free:
/// a booking from the 17th to the 25th lets the next one start on the 25th.
/// </summary>
public class RentalWorkflow
{
    public const int MaxRentalDays = 90;

    private readonly ApplicationDbContext _db;
    private readonly DepositService _deposits;
    private readonly NotificationService _notifications;

    public RentalWorkflow(ApplicationDbContext db, DepositService deposits, NotificationService notifications)
    {
        _db = db;
        _deposits = deposits;
        _notifications = notifications;
    }

    private static readonly RentalStatus[] Holding = { RentalStatus.Pending, RentalStatus.Confirmed, RentalStatus.Completed };

    /// <summary>Bookings that still hold dates of this car (today or later).</summary>
    public Task<List<Rental>> ActiveBookingsAsync(int carId, int? exceptId = null)
    {
        var today = DateTime.Today;
        return _db.Rentals
            .Where(r => r.CarId == carId && r.Id != exceptId && Holding.Contains(r.Status) && r.EndDate > today)
            .OrderBy(r => r.StartDate)
            .ToListAsync();
    }

    /// <summary>
    /// The first day from which the car can be booked, given a wished start day: the end of the booking that
    /// overlaps it, followed through any booking that starts right after.
    /// </summary>
    public static DateTime FreeFrom(IEnumerable<Rental> bookings, DateTime start, DateTime end)
    {
        var free = start;
        foreach (var b in bookings.OrderBy(b => b.StartDate))
            if (b.StartDate < free.AddDays((end - start).Days) && free < b.EndDate) free = b.EndDate;
        return free;
    }

    /// <summary>Checks the dates, holds the deposit and saves the booking. The card itself is never stored.</summary>
    public async Task<RentalResult> SubmitAsync(Car car, ApplicationUser user, DateTime start, DateTime end, string? notes, CardDetails card, CancellationToken ct)
    {
        var bookings = await ActiveBookingsAsync(car.Id);
        var clash = bookings.Where(b => b.StartDate < end && start < b.EndDate).OrderBy(b => b.StartDate).FirstOrDefault();
        if (clash is not null)
            return RentalResult.Fail("Sorry, this car is already booked from {0} to {1}. It will be available for booking from {2}.",
                clash.StartDate, clash.EndDate, FreeFrom(bookings, start, end));

        var total = (end - start).Days * car.DailyRate!.Value;
        var deposit = DepositService.For(total);
        var (payment, error) = await _deposits.HoldAsync<RentalPayment>(card, deposit, $"CarHub rental deposit - {car.Title}", ct);
        if (payment is null) return RentalResult.Fail("payment:" + error);

        var rental = new Rental
        {
            CarId = car.Id,
            UserId = user.Id,
            StartDate = start,
            EndDate = end,
            Notes = notes,
            TotalPrice = total,
            Status = RentalStatus.Pending,
            Payment = payment,
        };
        _db.Rentals.Add(rental);
        try
        {
            await _db.SaveChangesAsync(ct);
            _notifications.AddForAdmins(
                "{0} booked the {1} from {2} to {3} and paid a {4} deposit (held on the card until you decide).",
                "bi-calendar-plus", $"/Admin/Rentals#rental-{rental.Id}", PurchaseWorkflow.NameOf(user), car.Title,
                PurchaseWorkflow.Day(start), PurchaseWorkflow.Day(end), PurchaseWorkflow.Usd(deposit));
            _notifications.AddForUser(user.Id,
                "Your booking for the {0} from {1} to {2} was sent. A {3} deposit is held on your card ending in {4}; it is only charged if the booking is confirmed.",
                "bi-hourglass-split", $"/Rentals/Receipt/{rental.Id}", car.Title, PurchaseWorkflow.Day(start), PurchaseWorkflow.Day(end),
                PurchaseWorkflow.Usd(deposit), payment.CardLast4);
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            if (rental.Id == 0) await _deposits.VoidUnsavedAsync(payment);
            throw;
        }
        rental.Car = car;
        return new RentalResult(true, Rental: rental);
    }

    /// <summary>The customer cancels a booking that hasn't been decided yet; the hold is released.</summary>
    public async Task<RentalResult> CancelAsync(int rentalId, string userId)
    {
        var rental = await Load(rentalId);
        if (rental is null || rental.UserId != userId) return RentalResult.Fail("not_found");
        if (rental.Status != RentalStatus.Pending)
            return RentalResult.Fail("Only bookings waiting for confirmation can be cancelled here. For a confirmed booking, please contact us.");

        rental.Status = RentalStatus.Cancelled;
        var released = await _deposits.ReleaseAsync(rental.Payment);
        _notifications.AddForAdmins(
            released ? "{0} cancelled the booking for the {1} ({2} to {3}). The {4} deposit hold was released." : "{0} cancelled the booking for the {1} ({2} to {3}).",
            "bi-calendar-x", $"/Admin/Rentals#rental-{rental.Id}", PurchaseWorkflow.NameOf(rental.User), rental.Car?.Title ?? "",
            PurchaseWorkflow.Day(rental.StartDate), PurchaseWorkflow.Day(rental.EndDate), PurchaseWorkflow.Usd(rental.Payment?.Amount ?? 0));
        await _db.SaveChangesAsync();
        return new RentalResult(true, Rental: rental);
    }

    /// <summary>An admin's decision on a booking.</summary>
    public async Task<RentalResult> ChangeStatusAsync(int rentalId, RentalStatus to)
    {
        var rental = await Load(rentalId);
        if (rental is null) return RentalResult.Fail("not_found");
        if (rental.Status == to) return new RentalResult(true, Rental: rental);

        var result = (rental.Status, to) switch
        {
            (RentalStatus.Pending, RentalStatus.Confirmed) => await ConfirmAsync(rental),
            (RentalStatus.Pending, RentalStatus.Rejected) => await DeclineAsync(rental),
            (RentalStatus.Confirmed, RentalStatus.Completed) => PickUp(rental),
            (RentalStatus.Confirmed, RentalStatus.Rejected) => await CancelConfirmationAsync(rental),
            // The customer picked up the car and paid the rest: nothing can undo that from the website.
            (RentalStatus.Completed, _) => RentalResult.Fail("A completed booking is final: the customer picked up the car and paid in full, so it can't be cancelled or changed."),
            _ => RentalResult.Fail("This status change isn't allowed."),
        };
        if (result.Ok) await _db.SaveChangesAsync();
        return result with { Rental = rental };
    }

    private async Task<RentalResult> ConfirmAsync(Rental rental)
    {
        var others = await ActiveBookingsAsync(rental.CarId, rental.Id);
        if (others.Any(b => b.Status != RentalStatus.Pending && b.StartDate < rental.EndDate && rental.StartDate < b.EndDate))
            return RentalResult.Fail("Another confirmed booking overlaps these dates.");
        if (rental.Car is { IsAvailable: false })
            return RentalResult.Fail("The {0} is no longer on the website (sold or hidden), so this booking can't be confirmed.", rental.Car.Title);

        var (charged, error) = await _deposits.CaptureAsync(rental.Payment);
        if (!charged) return RentalResult.Fail("The deposit could not be charged ({0}). The booking was not confirmed.", error ?? "");

        rental.Status = RentalStatus.Confirmed;
        _notifications.AddForUser(rental.UserId,
            "Your booking for the {0} from {1} to {2} was confirmed! The {3} deposit has been charged. Pay the rest when you pick up the car.",
            "bi-check-circle", $"/Rentals/Receipt/{rental.Id}", rental.Car?.Title ?? "", PurchaseWorkflow.Day(rental.StartDate),
            PurchaseWorkflow.Day(rental.EndDate), PurchaseWorkflow.Usd(rental.Payment?.Amount ?? 0));
        return new RentalResult(true);
    }

    private async Task<RentalResult> DeclineAsync(Rental rental)
    {
        rental.Status = RentalStatus.Rejected;
        var released = await _deposits.ReleaseAsync(rental.Payment);
        _notifications.AddForUser(rental.UserId,
            released ? "Your booking for the {0} from {1} to {2} was declined. The {3} deposit hold was released back to your card; nothing was charged."
                     : "Your booking for the {0} from {1} to {2} was declined.",
            "bi-x-circle", $"/Rentals/Receipt/{rental.Id}", rental.Car?.Title ?? "", PurchaseWorkflow.Day(rental.StartDate),
            PurchaseWorkflow.Day(rental.EndDate), PurchaseWorkflow.Usd(rental.Payment?.Amount ?? 0));
        return new RentalResult(true);
    }

    /// <summary>The customer picks up the car and pays the rest: final.</summary>
    private RentalResult PickUp(Rental rental)
    {
        if (DateTime.Today < rental.StartDate.Date)
            return RentalResult.Fail("The car can only be handed over on or after the pick-up date ({0}).", rental.StartDate);
        rental.Status = RentalStatus.Completed;
        _notifications.AddForUser(rental.UserId,
            "You picked up the {0}. Enjoy your trip! Please return it on {1}.",
            "bi-key", $"/Rentals/Receipt/{rental.Id}", rental.Car?.Title ?? "", PurchaseWorkflow.Day(rental.EndDate));
        return new RentalResult(true);
    }

    private async Task<RentalResult> CancelConfirmationAsync(Rental rental)
    {
        rental.Status = RentalStatus.Rejected;
        var refunded = await _deposits.ReleaseAsync(rental.Payment);
        _notifications.AddForUser(rental.UserId,
            refunded ? "The confirmation of your booking for the {0} from {1} to {2} was cancelled. The {3} deposit was refunded to your card."
                     : "The confirmation of your booking for the {0} from {1} to {2} was cancelled.",
            "bi-arrow-counterclockwise", $"/Rentals/Receipt/{rental.Id}", rental.Car?.Title ?? "", PurchaseWorkflow.Day(rental.StartDate),
            PurchaseWorkflow.Day(rental.EndDate), PurchaseWorkflow.Usd(rental.Payment?.Amount ?? 0));
        return new RentalResult(true);
    }

    private Task<Rental?> Load(int id) =>
        _db.Rentals.Include(r => r.Car).Include(r => r.User).Include(r => r.Payment).FirstOrDefaultAsync(r => r.Id == id);
}
