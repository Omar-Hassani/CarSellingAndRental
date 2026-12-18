using System.Globalization;
using System.Text.RegularExpressions;
using CarSellingAndRental.Models;

namespace CarSellingAndRental.Services.SmartSearch;

/// <summary>
/// The rules half of the hybrid smart search: recognises well-known English and Arabic words (brands, body types,
/// fuel, prices such as "under 30k" / "بأقل من 30 ألف", seats...) with no AI at all. It is precise but only knows
/// the words listed here; the AI model covers other phrasings (see <see cref="SmartSearchForm"/>).
/// </summary>
public static partial class SmartSearchRules
{
    private static readonly (ListingType Value, string[] Words)[] Listings =
    new[] {
        (ListingType.Rent, new[] { "rent", "rental", "renting", "hire", "per day", "a day", "/day", "weekend", "trip", "vacation", "holiday",
                            "ايجار", "للايجار", "استئجار", "استيجار", "اجار", "استاجر", "باليوم", "في اليوم", "يوميا", "اسبوع", "رحله", "عطله" }),
        (ListingType.Sale, new[] { "buy", "buying", "purchase", "for sale", "to own", "شراء", "اشتري", "لشراء", "للبيع", "امتلاك", "تملك" }),
    };

    private static readonly (BodyType Value, string[] Words)[] Bodies =
    new[] {
        (BodyType.SUV, new[] { "suv", "crossover", "4x4", "off-road", "offroad", "دفع رباعي", "جيب", "كروس اوفر" }),
        (BodyType.Sedan, new[] { "sedan", "saloon", "سيدان", "صالون" }),
        (BodyType.Hatchback, new[] { "hatchback", "hatch", "هاتشباك", "هاتش باك" }),
        (BodyType.Coupe, new[] { "coupe", "coupé", "كوبيه", "كوبي" }),
        (BodyType.Convertible, new[] { "convertible", "cabriolet", "cabrio", "roadster", "مكشوفه", "كشف" }),
        (BodyType.Pickup, new[] { "pickup", "pick-up", "pick up", "truck", "بيك اب", "بيكاب", "بكب", "وانيت" }),
        (BodyType.Van, new[] { "van", "minivan", "minibus", "فان", "باص", "ميني باص" }),
    };

    private static readonly (FuelType Value, string[] Words)[] Fuels =
    new[] {
        (FuelType.Electric, new[] { "electric", "ev", "كهربائيه", "كهربائي", "كهرباء" }),
        (FuelType.Hybrid, new[] { "hybrid", "هايبرد", "هايبريد", "هجين" }),
        (FuelType.Diesel, new[] { "diesel", "ديزل", "مازوت" }),
        (FuelType.Petrol, new[] { "petrol", "gasoline", "gas", "بنزين" }),
    };

    private static readonly (TransmissionType Value, string[] Words)[] Gearboxes =
    new[] {
        (TransmissionType.Automatic, new[] { "automatic", "auto", "اوتوماتيك", "اتوماتيك", "اوتوماتيكي", "اتوماتيكي", "جير اوتو" }),
        (TransmissionType.Manual, new[] { "manual", "stick shift", "stick", "يدوي", "جير عادي", "قير عادي" }),
    };

    private static readonly (string Value, string[] Words)[] SortWords =
    new[] {
        ("price_asc", new[] { "cheap", "cheapest", "budget", "affordable", "economical", "economy", "low cost", "رخيص", "رخيصه", "ارخص", "اقتصادي", "اقتصاديه", "بسعر مناسب" }),
        ("price_desc", new[] { "luxury", "luxurious", "premium", "expensive", "high end", "فاخره", "فاخر", "فخمه", "فخم", "غاليه" }),
        ("mileage", new[] { "low mileage", "low km", "ممشى قليل", "مشي قليل", "كيلومترات قليله" }),
        ("year", new[] { "newest", "latest", "new model", "brand new", "recent", "حديثه", "حديث", "جديده", "موديل جديد" }),
    };

    /// <summary>Fills the filters that can be recognised with certainty from known words.</summary>
    public static CarFilterViewModel Extract(string text, SmartSearchContext context)
    {
        var s = SmartSearchForm.Normalize(text);
        var result = new CarFilterViewModel { Ai = text };

        result.Type = First(s, Listings);
        result.Body = First(s, Bodies);
        result.Fuel = First(s, Fuels);
        result.Transmission = First(s, Gearboxes);
        result.Color = CarColors.Find(s);
        result.Sort = SortWords.FirstOrDefault(x => x.Words.Any(w => Has(s, w))).Value ?? "newest";

        // A model name also tells us the brand. "Land Cruiser" matches "Land Cruiser 300" (longest written prefix wins),
        // but a single word that is part of a brand ("Land" of Land Rover) is not enough.
        var model = context.Cars
            .Select(c => (Car: c, Name: ModelPrefixes(c.Model).FirstOrDefault(p => Has(s, p) &&
                (p.Contains(' ') || p.Any(char.IsDigit) || !context.Makes.Any(m => m.Contains(p, StringComparison.OrdinalIgnoreCase))))))
            .Where(x => x.Name is not null)
            .OrderByDescending(x => x.Name!.Length)
            .FirstOrDefault();
        if (model.Name is not null)
        {
            result.Q = model.Name;
            result.Make = model.Car.Make;
        }
        result.Make ??= context.Makes.FirstOrDefault(m => SmartSearchForm.Names(m).Any(n => Has(s, n)));

        if (SeatsRegex().Match(s) is { Success: true } seats) result.MinSeats = Math.Clamp(int.Parse(seats.Groups[1].Value), 2, 9);
        else if (Has(s, "big family") || Has(s, "large family") || (s.Contains("عائل") && s.Contains("كبير"))) result.MinSeats = 7;
        else if (Has(s, "family") || s.Contains("عائلي") || s.Contains("عائله")) result.MinSeats = 5;

        if (MaxPriceRegex().Match(s) is { Success: true } max) result.MaxPrice = Amount(max);
        if (MinPriceRegex().Match(s) is { Success: true } min) result.MinPrice = Amount(min);

        return result;
    }

    // "Land Cruiser 300" -> "Land Cruiser 300", "Land Cruiser", "Land" (single words need 2+ characters, e.g. "X5").
    private static IEnumerable<string> ModelPrefixes(string model)
    {
        var words = model.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var n = words.Length; n >= 1; n--)
        {
            var prefix = string.Join(' ', words.Take(n));
            if (prefix.Length >= 2) yield return prefix;
        }
    }

    /// <summary>
    /// True when the words carry information the rules don't already understand. The AI may only add a filter
    /// for such words - this stops it from reusing "family" or "manual" as a reason to pick a body type.
    /// </summary>
    public static bool HasUnknownWords(string evidence, IReadOnlySet<string> genericWords)
    {
        var known = KnownWords.Value;
        return SmartSearchForm.Normalize(evidence)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Any(w => !genericWords.Contains(w) && !known.Contains(w) && !w.Any(char.IsDigit));
    }

    private static readonly Lazy<HashSet<string>> KnownWords = new(() =>
    {
        var phrases = Listings.SelectMany(x => x.Words)
            .Concat(Bodies.SelectMany(x => x.Words)).Concat(Fuels.SelectMany(x => x.Words))
            .Concat(Gearboxes.SelectMany(x => x.Words)).Concat(SortWords.SelectMany(x => x.Words))
            .Concat(new[] { "family", "big", "large", "عائلي", "عائليه", "عائله", "كبيره", "كبير", "seats", "people", "مقاعد", "ركاب",
                     "under", "below", "over", "less", "more", "than", "dollars", "usd", "اقل", "باقل", "اكثر", "دولار", "الف",
                     "color", "colour", "لون", "لونها", "باللون" })
            .Concat(CarColors.AllWords);
        return phrases.SelectMany(p => SmartSearchForm.Normalize(p).Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToHashSet();
    });

    private static readonly string[] CarWords = new[] { "car", "cars", "vehicle", "vehicles", "سياره", "سيارات", "عربيه" };

    // Requests that mention cars but aren't about shopping for one ("write a poem about a car").
    private static readonly string[] TaskWords =
        new[] { "poem", "story", "joke", "song", "essay", "code", "homework", "translate", "قصيده", "شعر", "قصه", "نكته", "اغنيه", "مقال", "ترجم", "كود", "واجب" };

    /// <summary>
    /// True for messages that are clearly about finding a car ("ما هي أرخص سيارة للإيجار؟"). The assistant accepts them
    /// without asking the model, whose topic check sometimes misjudges short questions in a long conversation.
    /// </summary>
    public static bool IsClearlyAboutCars(string text) =>
        !IsCreativeTask(text) &&
        HasAnyWord(text, CarWords.Concat(Listings.SelectMany(x => x.Words)).Concat(Bodies.SelectMany(x => x.Words))
            .Concat(Fuels.SelectMany(x => x.Words)).Concat(Gearboxes.SelectMany(x => x.Words)));

    /// <summary>True for writing tasks such as poems, stories or code, even when they mention cars.</summary>
    public static bool IsCreativeTask(string text) => HasAnyWord(text, TaskWords);

    public static bool HasAnyWord(string text, IEnumerable<string> words)
    {
        var s = SmartSearchForm.Normalize(text);
        return words.Any(w => Has(s, w));
    }

    private static T? First<T>(string s, (T Value, string[] Words)[] table) where T : struct =>
        table.Where(x => x.Words.Any(w => Has(s, w))).Select(x => (T?)x.Value).FirstOrDefault();

    // Latin words must match whole words ("van" must not match "advance"); Arabic words may carry prefixes (للايجار).
    public static bool Has(string normalized, string word)
    {
        var w = SmartSearchForm.Normalize(word);
        if (w.Length == 0) return false;
        return w.Any(c => c is >= 'a' and <= 'z')
            ? Regex.IsMatch(normalized, $@"(?<![a-z0-9]){Regex.Escape(w)}(?![a-z0-9])")
            : normalized.Contains(w);
    }

    private static decimal? Amount(Match m)
    {
        if (!decimal.TryParse(m.Groups["n"].Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) || n <= 0)
            return null;
        if (m.Groups["k"].Success && n < 1000) n *= 1000;
        return Math.Min(n, 10_000_000);
    }

    private const string Number = @"(?<n>\d+(?:[.,]\d+)?)\s*(?<k>k\b|الف|الاف|thousand)?";

    [GeneratedRegex(@"(?:under|below|less than|cheaper than|max(?:imum)?|up to|within|budget(?: of| is)?|no more than|not more than|باقل من|اقل من|تحت|حدود|بحدود|لا يتجاوز|لا تتجاوز|ميزانيتي|ميزانيه)\s*(?:of\s*|about\s*|around\s*)?" + Number)]
    private static partial Regex MaxPriceRegex();

    [GeneratedRegex(@"(?:over|above|more than|at least|minimum|اكثر من|فوق|على الاقل)\s*" + Number)]
    private static partial Regex MinPriceRegex();

    [GeneratedRegex(@"(\d)\s*(?:-\s*)?(?:seats?|seater|people|persons|passengers|مقاعد|مقعد|ركاب|اشخاص|افراد)")]
    private static partial Regex SeatsRegex();
}
