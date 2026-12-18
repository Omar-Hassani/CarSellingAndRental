using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CarSellingAndRental.Models;

namespace CarSellingAndRental.Services.SmartSearch;

/// <summary>
/// Turns a sentence such as "cheap automatic family car to rent, under $60 a day" into the filters of the Cars page.
/// The AI model fills a fixed JSON form (structured output) and must quote the words each filter comes from;
/// the app then verifies every filter against the sentence, so the model can't invent criteria.
/// </summary>
public interface ISmartSearchParser
{
    Task<CarFilterViewModel> ParseAsync(string text, SmartSearchContext context, CancellationToken ct);
}

/// <summary>What the inventory contains, so the model can only pick values that really exist.</summary>
public record SmartSearchContext(IReadOnlyList<string> Makes, IReadOnlyList<CarName> Cars);

public record CarName(string Make, string Model);

public class SmartSearchUnavailableException : Exception
{
    public SmartSearchUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}

public static partial class SmartSearchForm
{
    public const int MaxTextLength = 300;

    private static readonly string[] Fields =
        new[] { "listing", "make", "model", "body_type", "fuel", "transmission", "min_seats", "min_price", "max_price", "sort" };
    private static readonly string[] Sorts = new[] { "price_asc", "price_desc", "year", "mileage" };

    // Arabic spellings of the brands, so "تويوتا" can be verified as evidence for Toyota.
    private static readonly Dictionary<string, string[]> MakeAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Audi"] = new[] { "أودي", "اودي" }, ["BMW"] = new[] { "بي ام", "بي إم", "بمو" }, ["Chevrolet"] = new[] { "شفروليه", "شيفروليه", "شفر" },
        ["Ford"] = new[] { "فورد" }, ["Honda"] = new[] { "هوندا" }, ["Hyundai"] = new[] { "هيونداي", "هونداي" }, ["Jeep"] = new[] { "جيب رانجلر", "جيب شيروكي" }, // plain "جيب" usually means any SUV
        ["Kia"] = new[] { "كيا" }, ["Land Rover"] = new[] { "لاند روفر", "رنج" }, ["Lexus"] = new[] { "لكزس", "ليكزس" }, ["Mazda"] = new[] { "مازدا" },
        ["Mercedes-Benz"] = new[] { "مرسيدس", "مرسيدس بنز", "Mercedes", "Benz" }, ["Nissan"] = new[] { "نيسان" }, ["Porsche"] = new[] { "بورش" },
        ["Tesla"] = new[] { "تسلا" }, ["Toyota"] = new[] { "تويوتا" }, ["Volkswagen"] = new[] { "فولكس", "فولكس فاجن", "VW" },
    };

    private const string Instructions = """
        You read a car shopper's search sentence (English or Arabic) for CarHub, a site that sells and rents cars,
        and list ONLY the filters the shopper explicitly asked for. Most sentences contain just 1 to 3 filters.
        For every filter, "evidence" must be the exact words copied from the sentence that ask for it.
        If no words in the sentence ask for a field, do not include that field. Never guess.

        Fields and allowed values:
        - listing: "rent" (rent, hire, per day, إيجار, استئجار) or "sale" (buy, purchase, شراء, أشتري).
        - make: a brand from this list: {{MAKES}}. Arabic names count (تويوتا = Toyota, مرسيدس = Mercedes-Benz).
        - model: a model name written in the sentence, e.g. "Camry", "Land Cruiser".
        - body_type: SUV, Sedan, Hatchback, Coupe, Convertible, Pickup or Van (جيب/دفع رباعي = SUV, مكشوفة = Convertible).
        - fuel: Electric, Hybrid, Diesel or Petrol (كهربائية = Electric, هايبرد = Hybrid, ديزل = Diesel, بنزين = Petrol).
        - transmission: Automatic (automatic, أوتوماتيك) or Manual (manual, يدوي, عادي).
        - min_seats: a number: "family"/"عائلية" = 5, "big family"/"7 seats"/"عائلة كبيرة" = 7.
        - max_price: a number from words like "under 30k", "below $70", "less than", "بأقل من 30 ألف" ("30k" and "30 ألف" = 30000).
        - min_price: a number from words like "over 50k", "more than", "أكثر من".
        - sort: price_asc (cheap, cheapest, رخيصة, اقتصادية), price_desc (luxury, فاخرة), year (newest, حديثة), mileage (low mileage).

        Examples:
        "electric car" -> [{"field":"fuel","value":"Electric","evidence":"electric"}]
        "cheap SUV to rent" -> [{"field":"sort","value":"price_asc","evidence":"cheap"},{"field":"body_type","value":"SUV","evidence":"SUV"},{"field":"listing","value":"rent","evidence":"to rent"}]
        "أريد شراء كيا بأقل من 20 ألف" -> [{"field":"listing","value":"sale","evidence":"شراء"},{"field":"make","value":"Kia","evidence":"كيا"},{"field":"max_price","value":"20000","evidence":"بأقل من 20 ألف"}]
        """;

    public static string InstructionsFor(SmartSearchContext context) => Instructions.Replace("{{MAKES}}", string.Join(", ", context.Makes));

    /// <summary>The JSON schema the model must follow: a list of {field, value, evidence}.</summary>
    public static JsonObject Schema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["filters"] = new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["field"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(Fields.Select(f => (JsonNode)f).ToArray()) },
                        ["value"] = new JsonObject { ["type"] = "string" },
                        ["evidence"] = new JsonObject { ["type"] = "string" },
                    },
                    ["required"] = new JsonArray("field", "value", "evidence"),
                    ["additionalProperties"] = false,
                },
            },
        },
        ["required"] = new JsonArray("filters"),
        ["additionalProperties"] = false,
    };

    /// <summary>Verifies the model's filters against the sentence and maps the valid ones to the Cars page filters.</summary>
    public static CarFilterViewModel ToFilter(string json, string text, SmartSearchContext context)
    {
        JsonElement filters;
        try
        {
            using var doc = JsonDocument.Parse(json);
            filters = doc.RootElement.TryGetProperty("filters", out var f) && f.ValueKind == JsonValueKind.Array ? f.Clone() : default;
        }
        catch (JsonException ex)
        {
            throw new SmartSearchUnavailableException("The AI returned an invalid answer.", ex);
        }

        // 1) Rules: filters recognised with certainty from known words.
        var result = SmartSearchRules.Extract(text, context);
        if (filters.ValueKind != JsonValueKind.Array) return result;

        // 2) AI: may fill the fields the rules left empty, but every value must pass the checks below.
        //    Listing, brand and model come from the rules only - those words are easy to recognise and costly to get wrong.
        var sentence = Normalize(text);
        string? minPriceEvidence = null, maxPriceEvidence = null;
        var fromRules = (result.Body, result.Fuel, result.Transmission, result.MinSeats, result.MinPrice, result.MaxPrice, result.Sort);

        foreach (var item in filters.EnumerateArray())
        {
            var field = Get(item, "field");
            var value = Get(item, "value");
            var evidence = Get(item, "evidence");
            // Grounding check: the quoted words must really be in the sentence and say more than "car" or "I want".
            if (field is null || value is null || evidence is null || !sentence.Contains(Normalize(evidence)) || IsGeneric(evidence)) continue;
            // Words-based fields also need words the rules don't already understand (prices are checked by their number).
            if (field is "body_type" or "fuel" or "transmission" or "min_seats" or "sort" &&
                !SmartSearchRules.HasUnknownWords(evidence, GenericWords)) continue;

            switch (field)
            {
                case "body_type" when fromRules.Body is null: result.Body = ParseEnum<BodyType>(value) ?? result.Body; break;
                case "fuel" when fromRules.Fuel is null: result.Fuel = ParseEnum<FuelType>(value) ?? result.Fuel; break;
                case "transmission" when fromRules.Transmission is null:
                    result.Transmission = ParseEnum<TransmissionType>(value) ?? result.Transmission;
                    break;
                case "min_seats" when fromRules.MinSeats is null:
                    if (ParseNumber(value) is { } seats) result.MinSeats = (int)Math.Clamp(seats, 2, 9);
                    break;
                case "min_price" when fromRules.MinPrice is null && fromRules.MaxPrice is null:
                case "max_price" when fromRules.MaxPrice is null && fromRules.MinPrice is null:
                    // A price needs a number in its evidence; otherwise the model made it up.
                    if (!DigitRegex().IsMatch(evidence) || ParseNumber(value, evidence) is not { } price) break;
                    if (field == "min_price") { result.MinPrice = price; minPriceEvidence = evidence; }
                    else { result.MaxPrice = price; maxPriceEvidence = evidence; }
                    break;
                case "sort" when fromRules.Sort == "newest":
                    if (Sorts.Contains(value)) result.Sort = value;
                    break;
            }
        }

        // "under 60k" must not become both a minimum and a maximum.
        if (minPriceEvidence is not null && minPriceEvidence == maxPriceEvidence) result.MinPrice = null;
        if (result.MinPrice > result.MaxPrice) (result.MinPrice, result.MaxPrice) = (result.MaxPrice, result.MinPrice);
        return result;
    }

    // Words that don't ask for anything specific ("car", "I want", "سيارة"...).
    internal static readonly HashSet<string> GenericWords =
    new HashSet<string> {
        "a", "an", "the", "i", "want", "need", "looking", "for", "car", "cars", "vehicle", "auto", "something", "good", "nice", "one", "me", "to", "with",
        "اريد", "ابحث", "عن", "بدي", "ابغى", "سياره", "سيارات", "عربيه", "واحده", "جيده", "لي", "في", "من", "على",
    };

    private static bool IsGeneric(string evidence) =>
        Normalize(evidence).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(GenericWords.Contains);

    internal static IEnumerable<string> Names(string make) => MakeAliases.TryGetValue(make, out var aliases) ? aliases.Prepend(make) : new[] { make };

    private static string? Get(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String &&
        v.GetString()?.Trim() is { Length: > 0 } s ? s : null;

    private static TEnum? ParseEnum<TEnum>(string value) where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, true, out var e) && Enum.IsDefined(e) ? e : null;

    // "30000", "30k", "30,000" or "30" with evidence "30 ألف" -> 30000. Arabic-Indic digits are accepted.
    private static decimal? ParseNumber(string value, string? evidence = null)
    {
        var digits = ToLatinDigits(value).Replace(",", "");
        var match = NumberRegex().Match(digits);
        if (!match.Success || !decimal.TryParse(match.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) || number <= 0)
            return null;
        var context = ToLatinDigits($"{value} {evidence}").ToLowerInvariant();
        if (number < 1000 && (ThousandsRegex().IsMatch(context))) number *= 1000;
        return Math.Min(number, 10_000_000);
    }

    private static string ToLatinDigits(string s) =>
        new(s.Select(c => c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c).ToArray());

    // Lower-case, Latin digits, unified Arabic letters (أ/إ/آ -> ا, ة -> ه, ى -> ي) and single spaces.
    internal static string Normalize(string s)
    {
        var t = ToLatinDigits(s).ToLowerInvariant()
            .Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ة', 'ه').Replace('ى', 'ي').Replace("$", "");
        return SpacesRegex().Replace(t, " ").Trim();
    }

    [GeneratedRegex(@"\d")] private static partial Regex DigitRegex();
    [GeneratedRegex(@"\d+(\.\d+)?")] private static partial Regex NumberRegex();
    [GeneratedRegex(@"\d\s*k\b|الف|ألف|آلاف|الاف|thousand")] private static partial Regex ThousandsRegex();
    [GeneratedRegex(@"\s+")] private static partial Regex SpacesRegex();
}
