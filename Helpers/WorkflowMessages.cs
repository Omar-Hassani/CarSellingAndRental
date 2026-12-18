using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Helpers;

/// <summary>Turns a purchase or booking workflow error (an English key and its values) into a translated message.</summary>
public static class WorkflowMessages
{
    public static string Translate(IStringLocalizer l, string? errorKey, object[]? args)
    {
        if (errorKey?.StartsWith("payment:") == true)
        {
            return errorKey["payment:".Length..] switch
            {
                "invalid_number" => l["The card number is not valid. Please check it and try again."].Value + " " +
                    l["This demo payment gateway accepts only the card number 4242 4242 4242 4242."].Value,
                "expired_card" => l["The card has expired or the expiry date is wrong."].Value,
                "invalid_cvc" => l["The CVC is not valid."].Value,
                "card_declined" => l["Your card was declined. Please use another card."].Value,
                "insufficient_funds" => l["Your card doesn't have enough funds for the deposit."].Value,
                _ => l["The payment could not be completed. Please try again."].Value,
            };
        }
        // Dates are shown in the reader's language.
        var values = (args ?? Array.Empty<object>()).Select(a => a is DateTime d ? d.LongDate() : a).ToArray();
        return l[errorKey ?? "", values].Value;
    }

    /// <summary>Arabic keyboards type ٠-٩ (and Persian ۰-۹); the payment gateway and int.Parse need 0-9.</summary>
    public static string LatinDigits(string s) =>
        new(s.Select(c => c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c).ToArray());
}
