using System.Security.Cryptography;

namespace CarSellingAndRental.Services.Payments;

/// <summary>The card as typed by the customer. It is only passed to the gateway and is never saved or logged.</summary>
public record CardDetails(string HolderName, string Number, int ExpiryMonth, int ExpiryYear, string Cvc);

/// <summary>
/// What the gateway answered. <see cref="ErrorCode"/> is one of: invalid_number, expired_card, invalid_cvc,
/// card_declined, insufficient_funds, invalid_transaction.
/// </summary>
public record GatewayResult(bool Success, string? TransactionId = null, string? ErrorCode = null, string? CardBrand = null, string? CardLast4 = null)
{
    public static GatewayResult Fail(string code) => new(false, ErrorCode: code);
}

/// <summary>
/// A card payment gateway, in the "authorize then capture" style used by real gateways:
/// <see cref="AuthorizeAsync"/> holds the amount on the card, <see cref="CaptureAsync"/> charges the hold,
/// <see cref="VoidAsync"/> releases it, and <see cref="RefundAsync"/> gives back money already charged.
/// </summary>
public interface IPaymentGateway
{
    Task<GatewayResult> AuthorizeAsync(CardDetails card, decimal amount, string description, CancellationToken ct = default);
    Task<GatewayResult> CaptureAsync(string transactionId, decimal amount, CancellationToken ct = default);
    Task<GatewayResult> VoidAsync(string transactionId, CancellationToken ct = default);
    Task<GatewayResult> RefundAsync(string transactionId, decimal amount, CancellationToken ct = default);
}

/// <summary>
/// A demo gateway for the graduation project: it checks the card the way a real gateway does (Luhn checksum,
/// expiry date, CVC) but moves no real money. It accepts exactly one card number, the test card
/// 4242 4242 4242 4242 (also typed in Arabic digits), for every purchase and every account; any other number is rejected.
/// To accept real payments, register another <see cref="IPaymentGateway"/> in Program.cs.
/// </summary>
public class DemoPaymentGateway : IPaymentGateway
{
    /// <summary>The only card number this demo gateway accepts.</summary>
    public const string AcceptedCard = "4242424242424242";

    public Task<GatewayResult> AuthorizeAsync(CardDetails card, decimal amount, string description, CancellationToken ct = default)
    {
        var number = new string(card.Number.Where(c => c is >= '0' and <= '9').ToArray());
        if (number.Length is < 13 or > 19 || !PassesLuhn(number) || number != AcceptedCard) return Task.FromResult(GatewayResult.Fail("invalid_number"));

        var now = DateTime.UtcNow;
        var year = card.ExpiryYear < 100 ? 2000 + card.ExpiryYear : card.ExpiryYear;
        if (card.ExpiryMonth is < 1 or > 12 || year < now.Year || (year == now.Year && card.ExpiryMonth < now.Month) || year > now.Year + 20)
            return Task.FromResult(GatewayResult.Fail("expired_card"));

        var brand = BrandOf(number);
        var cvcLength = brand == "Amex" ? 4 : 3;
        if (card.Cvc.Length != cvcLength || !card.Cvc.All(c => c is >= '0' and <= '9')) return Task.FromResult(GatewayResult.Fail("invalid_cvc"));

        if (amount <= 0) return Task.FromResult(GatewayResult.Fail("invalid_transaction"));

        return Task.FromResult(new GatewayResult(true, NewTransactionId(), CardBrand: brand, CardLast4: number[^4..]));
    }

    public Task<GatewayResult> CaptureAsync(string transactionId, decimal amount, CancellationToken ct = default) => Ok(transactionId);
    public Task<GatewayResult> VoidAsync(string transactionId, CancellationToken ct = default) => Ok(transactionId);
    public Task<GatewayResult> RefundAsync(string transactionId, decimal amount, CancellationToken ct = default) => Ok(transactionId);

    private static Task<GatewayResult> Ok(string transactionId) =>
        Task.FromResult(string.IsNullOrEmpty(transactionId) ? GatewayResult.Fail("invalid_transaction") : new GatewayResult(true, transactionId));

    // "PAY-" + 12 random characters, e.g. PAY-7F3K9Q2M8XWD.
    private static string NewTransactionId()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return "PAY-" + new string(Enumerable.Range(0, 12).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
    }

    public static string BrandOf(string number) => number switch
    {
        _ when number.StartsWith('4') => "Visa",
        _ when number.Length >= 2 && int.Parse(number[..2]) is >= 51 and <= 55 => "Mastercard",
        _ when number.Length >= 4 && int.Parse(number[..4]) is >= 2221 and <= 2720 => "Mastercard",
        _ when number.StartsWith("34") || number.StartsWith("37") => "Amex",
        _ => "Card",
    };

    /// <summary>The checksum every real card number satisfies; it catches almost all typing mistakes.</summary>
    public static bool PassesLuhn(string digits)
    {
        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (doubleIt && (d *= 2) > 9) d -= 9;
            sum += d;
            doubleIt = !doubleIt;
        }
        return sum % 10 == 0;
    }
}
