using System.Globalization;
using System.Text.RegularExpressions;
using CarSellingAndRental.Models;

namespace CarSellingAndRental.Services.AdminAi;

/// <summary>The details typed into the admin car form, sent to the AI tools.</summary>
public record CarFacts(
    string? Make, string? Model, int? Year, string? BodyType, string? FuelType, string? Transmission,
    int? Mileage, int? Seats, string? Color, string? ListingType, decimal? Price, decimal? DailyRate, string? Style);

public record DescriptionResult(string Text, IReadOnlyList<string> Warnings);

/// <summary>Writes a listing description with an AI model (Ollama or Claude, see the implementations).</summary>
public interface ICarDescriptionWriter
{
    Task<DescriptionResult> WriteAsync(CarFacts facts, CancellationToken ct);
}

public class AdminAiUnavailableException : Exception
{
    public AdminAiUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>
/// The prompt and the fact check shared by every engine. Small models like to "improve" a listing with a sunroof
/// or a made-up service history, so the text is checked against the facts and rewritten if it invents anything.
/// </summary>
public static partial class DescriptionRules
{
    public const int MaxAttempts = 3;

    // Equipment and history claims that are only allowed if the admin typed them (the form has no such fields).
    private static readonly string[] RiskyClaims =
    new[] {
        "sunroof", "moonroof", "panoramic", "leather", "navigation", "gps", "heated", "ventilated", "camera", "sensors",
        "bluetooth", "carplay", "android auto", "cruise control", "keyless", "warranty", "one owner", "single owner",
        "first owner", "accident", "never been", "garage kept", "showroom", "mint", "brand new", "service history", "upgraded",
    };

    public static string Prompt(CarFacts f)
    {
        var style = f.Style?.ToLowerInvariant() switch
        {
            "friendly" => "warm and friendly, speaking directly to the reader",
            "short" => "short and punchy: 2 sentences, at most 40 words",
            _ => "professional and confident",
        };
        var length = f.Style?.ToLowerInvariant() == "short" ? "2 sentences" : "3 to 4 sentences (60 to 90 words)";

        return $"""
            Write the description for a car listing on CarHub, a website that sells and rents cars.

            Facts (the ONLY facts you may use):
            {FactLines(f)}

            Rules:
            - {length}, in English, plain text, no title, no bullet points, no emojis.
            - Tone: {style}.
            - Use only the facts above. Do not invent equipment (sunroof, leather, navigation, cameras...), condition, owners,
              accident or service history, warranty or any number that is not in the facts.
            - Describe what the facts mean for the driver (e.g. 7 seats = room for the whole family, low mileage = little wear,
              automatic = relaxed city driving, hybrid/electric = lower running costs).
            - Do not mention the price.
            """;
    }

    private static string FactLines(CarFacts f)
    {
        var lines = new List<string>();
        void Add(string label, object? value) { if (value is not null && value.ToString() is { Length: > 0 } s) lines.Add($"- {label}: {s}"); }
        Add("Car", $"{f.Year} {f.Make} {f.Model}".Trim());
        Add("Body type", f.BodyType);
        Add("Fuel", f.FuelType);
        Add("Transmission", f.Transmission);
        Add("Mileage", f.Mileage is { } km ? $"{km.ToString("N0", CultureInfo.InvariantCulture)} km" : null);
        Add("Seats", f.Seats);
        Add("Color", f.Color);
        Add("Offered for", f.ListingType switch { "Sale" => "sale", "Rent" => "rent", "Both" => "sale and rent", _ => null });
        return string.Join('\n', lines);
    }

    /// <summary>Returns the problems found in the text; an empty list means it only uses the facts.</summary>
    public static List<string> Check(string text, CarFacts f)
    {
        var problems = new List<string>();
        var lower = text.ToLowerInvariant();

        // Every number in the text must come from the facts.
        var allowed = new HashSet<decimal>();
        void Allow(decimal? n) { if (n is { } v) { allowed.Add(v); if (v >= 1000) allowed.Add(Math.Round(v / 1000)); } }
        Allow(f.Year); Allow(f.Mileage); Allow(f.Seats);
        // Numbers that are part of the name ("CX-5", "Model 3", "Land Cruiser 300").
        foreach (Match m in NumberRegex().Matches($"{f.Make} {f.Model}"))
            if (decimal.TryParse(m.Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var part)) allowed.Add(part);
        foreach (Match m in NumberRegex().Matches(text))
        {
            if (decimal.TryParse(m.Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) && !allowed.Contains(n))
                problems.Add($"the number {m.Value} is not in the facts");
        }

        foreach (var claim in RiskyClaims)
            if (Regex.IsMatch(lower, $@"\b{Regex.Escape(claim)}") && !(f.Color ?? "").Contains(claim, StringComparison.OrdinalIgnoreCase))
                problems.Add($"\"{claim}\" is not in the facts");

        if (f.Make is { Length: > 0 } make && !lower.Contains(make.ToLowerInvariant()))
            problems.Add($"the make \"{make}\" is missing");
        if (text.Length < 40) problems.Add("the text is too short");
        return problems;
    }

    public static string FixRequest(IEnumerable<string> problems) =>
        "Rewrite the description. Problems: " + string.Join("; ", problems) +
        ". Use only the facts given. Reply with the new description only.";

    // Removes quotes or a "Description:" label that models sometimes add around the text.
    public static string Clean(string text)
    {
        var t = text.Trim().Trim('"', '“', '”').Trim();
        t = LabelRegex().Replace(t, "");
        return t.Trim();
    }

    [GeneratedRegex(@"\d[\d,]*(\.\d+)?")] private static partial Regex NumberRegex();
    [GeneratedRegex(@"^(description|listing)\s*:\s*", RegexOptions.IgnoreCase)] private static partial Regex LabelRegex();
}
