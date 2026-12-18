namespace CarSellingAndRental.Services.SmartSearch;

/// <summary>
/// Car colors in English and Arabic. The admin stores a color as free text ("White", "أبيض"...), so a search for
/// a color matches every spelling of it, and a sentence such as "تويوتا لون أبيض" is turned into the color White.
/// </summary>
public static class CarColors
{
    // The first word is the name shown and passed in links; the others are spellings that mean the same color.
    // Arabic words are written already normalized (ا not أ, ه not ة), the way SmartSearchForm.Normalize writes them.
    private static readonly (string Name, string[] Words)[] Colors =
    new[] {
        ("White", new[] { "white", "pearl", "ابيض", "بيضاء", "بيضا", "لؤلؤي" }),
        ("Black", new[] { "black", "اسود", "سوداء", "سودا" }),
        ("Silver", new[] { "silver", "فضي", "فضيه", "سيلفر" }),
        ("Grey", new[] { "grey", "gray", "رمادي", "رماديه", "رصاصي", "رصاصيه", "سكني" }),
        ("Red", new[] { "red", "احمر", "حمراء", "حمرا" }),
        ("Blue", new[] { "blue", "navy", "ازرق", "زرقاء", "زرقا", "كحلي" }),
        ("Green", new[] { "green", "اخضر", "خضراء", "خضرا" }),
        ("Yellow", new[] { "yellow", "اصفر", "صفراء", "صفرا" }),
        ("Orange", new[] { "orange", "برتقالي", "برتقاليه" }),
        ("Brown", new[] { "brown", "بني", "بنيه" }),
        ("Beige", new[] { "beige", "بيج", "سكري" }),
        ("Gold", new[] { "gold", "golden", "champagne", "ذهبي", "ذهبيه", "شمبانيا" }),
        ("Burgundy", new[] { "burgundy", "maroon", "wine", "عنابي", "عنابيه", "خمري", "نبيتي" }),
        ("Purple", new[] { "purple", "violet", "بنفسجي", "بنفسجيه", "موف" }),
    };

    public static IEnumerable<string> Names => Colors.Select(c => c.Name);

    private static readonly Dictionary<string, string> ArabicNames = new()
    {
        ["White"] = "أبيض", ["Black"] = "أسود", ["Silver"] = "فضي", ["Grey"] = "رمادي", ["Red"] = "أحمر", ["Blue"] = "أزرق", ["Green"] = "أخضر",
        ["Yellow"] = "أصفر", ["Orange"] = "برتقالي", ["Brown"] = "بني", ["Beige"] = "بيج", ["Gold"] = "ذهبي", ["Burgundy"] = "عنابي", ["Purple"] = "بنفسجي",
    };

    /// <summary>The color's name in the page language ("Red" -> "أحمر" in Arabic).</summary>
    public static string Display(string color, bool arabic)
    {
        var name = Canonical(color) ?? color.Trim();
        return arabic && ArabicNames.TryGetValue(name, out var ar) ? ar : name.ToLowerInvariant();
    }

    /// <summary>All the words of every color, so the AI can't reuse a color word as evidence for another filter.</summary>
    public static IEnumerable<string> AllWords => Colors.SelectMany(c => c.Words);

    /// <summary>The color asked for in the sentence, or null. Several colors in one sentence are too unclear to filter on.</summary>
    public static string? Find(string normalizedText)
    {
        var found = Colors.Where(c => c.Words.Any(w => SmartSearchRules.Has(normalizedText, w))).Select(c => c.Name).ToList();
        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>The color's standard name ("white", "أبيض" -> "White"), or null when it isn't a known color.</summary>
    public static string? Canonical(string? color)
    {
        if (string.IsNullOrWhiteSpace(color)) return null;
        var s = SmartSearchForm.Normalize(color);
        return Colors.FirstOrDefault(c => c.Name.Equals(s, StringComparison.OrdinalIgnoreCase) || c.Words.Contains(s)).Name;
    }

    /// <summary>
    /// The lower-case spellings a car's stored color may have for this color, for the database query:
    /// "White" -> "white", "pearl", "أبيض", "ابيض", "بيضاء"...
    /// </summary>
    public static List<string> StoredSpellings(string color)
    {
        var name = Canonical(color);
        if (name is null) return new() { color.Trim().ToLowerInvariant() };
        var words = Colors.First(c => c.Name == name).Words;
        // Stored Arabic may use hamza and ta marbuta (أبيض، فضية), so add those spellings of the normalized words.
        return words
            .SelectMany(w => new[] { w, w.Replace("ابيض", "أبيض").Replace("اسود", "أسود").Replace("احمر", "أحمر").Replace("ازرق", "أزرق")
                .Replace("اخضر", "أخضر").Replace("اصفر", "أصفر") })
            .SelectMany(w => w.EndsWith("ه") ? new[] { w, w[..^1] + "ة" } : new[] { w })
            .Prepend(name.ToLowerInvariant())
            .Distinct()
            .ToList();
    }
}
