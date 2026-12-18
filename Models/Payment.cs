namespace CarSellingAndRental.Models;

/// <summary>
/// A 10% deposit paid online. The money is first held on the card (authorized), then charged when an admin accepts
/// the purchase request or confirms the booking, or released if it is declined or withdrawn.
/// Only the card's brand and last 4 digits are kept: the full number and the CVC are never stored.
/// </summary>
public abstract class DepositPayment
{
    public int Id { get; set; }

    public decimal Amount { get; set; }

    public PaymentStatus Status { get; set; } = PaymentStatus.Authorized;

    /// <summary>The payment gateway's reference, also shown on the receipt.</summary>
    public string TransactionId { get; set; } = string.Empty;

    public string CardBrand { get; set; } = string.Empty;
    public string CardLast4 { get; set; } = string.Empty;
    public string CardHolder { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CapturedAt { get; set; }
    /// <summary>When the hold was released or the charge refunded.</summary>
    public DateTime? ReleasedAt { get; set; }
}

/// <summary>The deposit of a purchase request (table Payments).</summary>
public class Payment : DepositPayment
{
    public int PurchaseRequestId { get; set; }
    public PurchaseRequest? PurchaseRequest { get; set; }
}

/// <summary>The deposit of a rental booking (table RentalPayments).</summary>
public class RentalPayment : DepositPayment
{
    public int RentalId { get; set; }
    public Rental? Rental { get; set; }
}

public enum PaymentStatus
{
    /// <summary>Held on the card, not charged yet.</summary>
    Authorized,
    /// <summary>Charged (the admin accepted the request).</summary>
    Captured,
    /// <summary>The hold was released without charging.</summary>
    Voided,
    /// <summary>Charged, then given back.</summary>
    Refunded,
}
