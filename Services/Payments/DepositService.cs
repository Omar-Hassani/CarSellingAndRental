using CarSellingAndRental.Models;

namespace CarSellingAndRental.Services.Payments;

/// <summary>
/// The deposit steps shared by purchase requests and rental bookings: hold it, charge it, or give it back.
/// Each method updates the deposit's status; the caller saves the change with its own SaveChanges.
/// </summary>
public class DepositService
{
    public const decimal Rate = 0.10m;

    private readonly IPaymentGateway _gateway;

    public DepositService(IPaymentGateway gateway) => _gateway = gateway;

    /// <summary>10% of the amount, rounded to cents.</summary>
    public static decimal For(decimal amount) => Math.Round(amount * Rate, 2, MidpointRounding.AwayFromZero);

    /// <summary>Holds the deposit on the card. On success, fills a new deposit of type <typeparamref name="T"/>.</summary>
    public async Task<(T? Deposit, string? ErrorCode)> HoldAsync<T>(CardDetails card, decimal amount, string description, CancellationToken ct)
        where T : DepositPayment, new()
    {
        var hold = await _gateway.AuthorizeAsync(card, amount, description, ct);
        if (!hold.Success) return (null, hold.ErrorCode);
        return (new T
        {
            Amount = amount,
            TransactionId = hold.TransactionId!,
            CardBrand = hold.CardBrand ?? "Card",
            CardLast4 = hold.CardLast4 ?? "",
            CardHolder = card.HolderName.Trim(),
        }, null);
    }

    /// <summary>Releases a hold that was never saved (used when saving the request or booking failed).</summary>
    public Task VoidUnsavedAsync(DepositPayment deposit) => _gateway.VoidAsync(deposit.TransactionId, CancellationToken.None);

    /// <summary>Charges a held deposit. True when it is charged now or already was; false when the gateway refused.</summary>
    public async Task<(bool Ok, string? ErrorCode)> CaptureAsync(DepositPayment? deposit)
    {
        if (deposit is not { Status: PaymentStatus.Authorized }) return (true, null);
        var charge = await _gateway.CaptureAsync(deposit.TransactionId, deposit.Amount);
        if (!charge.Success) return (false, charge.ErrorCode);
        deposit.Status = PaymentStatus.Captured;
        deposit.CapturedAt = DateTime.UtcNow;
        return (true, null);
    }

    /// <summary>Gives the deposit back: releases a hold, or refunds a charge. False when there was nothing to give back.</summary>
    public async Task<bool> ReleaseAsync(DepositPayment? deposit)
    {
        if (deposit is null) return false;
        switch (deposit.Status)
        {
            case PaymentStatus.Authorized:
                if (!(await _gateway.VoidAsync(deposit.TransactionId)).Success) return false;
                deposit.Status = PaymentStatus.Voided;
                break;
            case PaymentStatus.Captured:
                if (!(await _gateway.RefundAsync(deposit.TransactionId, deposit.Amount)).Success) return false;
                deposit.Status = PaymentStatus.Refunded;
                break;
            default:
                return false;
        }
        deposit.ReleasedAt = DateTime.UtcNow;
        return true;
    }
}
