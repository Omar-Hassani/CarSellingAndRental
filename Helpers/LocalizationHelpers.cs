using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Helpers;

/// <summary>The site's two languages and small helpers for translating enums.</summary>
public static class Languages
{
    public const string English = "en";
    public const string Arabic = "ar";

    public static readonly CultureInfo[] Supported = new[] { CreateEnglish(), CreateArabic() };

    public static bool IsArabic => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Arabic;

    // Neutral cultures ("en", "ar") so they match the value the language button stores in the cookie.
    private static CultureInfo CreateEnglish() => new(English);

    // Arabic text and month names, but the Gregorian calendar and Latin digits/separators ("$41,500", "89000.00"),
    // so prices, dates and form values stay the same in both languages.
    private static CultureInfo CreateArabic()
    {
        var culture = new CultureInfo(Arabic);
        culture.NumberFormat = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        culture.DateTimeFormat.Calendar = new GregorianCalendar();
        return culture;
    }

    // Dates in the natural order of each language: "Nov 7, 2026" / "7 نوفمبر 2026".
    public static string ShortDate(this DateTime date) => date.ToString(IsArabic ? "d MMM" : "MMM d");
    public static string LongDate(this DateTime date) => date.ToString(IsArabic ? "d MMMM yyyy" : "MMM d, yyyy");
    public static string DayDate(this DateTime date) => date.ToString(IsArabic ? "dddd d MMMM yyyy" : "ddd, MMM d yyyy");

    /// <summary>Translated display name of an enum value, e.g. ListingType.Sale -> "For Sale" / "للبيع".</summary>
    public static string For(this IStringLocalizer localizer, Enum value) => localizer[value.DisplayName()];

    /// <summary>Options for a select list: the value stays the English enum name, the text is translated.</summary>
    public static IEnumerable<SelectListItem> EnumItems<TEnum>(this IStringLocalizer localizer) where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Select(v => new SelectListItem(localizer.For(v), v.ToString()));
}
