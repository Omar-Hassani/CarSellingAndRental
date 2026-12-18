using System.Text.Json;
using System.Text.Json.Nodes;
using CarSellingAndRental.Models;

namespace CarSellingAndRental.Services.AdminAi;

/// <summary>What the vision model recognised in a car photo, after validation.</summary>
public record PhotoFacts(
    bool IsCar, string? Make, string? Model, int? Year, string? BodyType, string? FuelType, int? Seats, string? Color,
    string Confidence, string? Note);

/// <summary>Recognises a car in a photo (make, model, body type, colour...) to pre-fill the admin form.</summary>
public interface IPhotoAnalyzer
{
    Task<PhotoFacts> AnalyzeAsync(byte[] image, string mediaType, IReadOnlyList<string> knownMakes, CancellationToken ct);
}

/// <summary>Prompt, JSON schema and validation shared by every vision engine.</summary>
public static class PhotoRules
{
    public const int MaxImageBytes = 5 * 1024 * 1024;

    public static readonly string[] Colors =
        new[] { "White", "Black", "Silver", "Grey", "Blue", "Red", "Green", "Yellow", "Orange", "Brown", "Beige", "Gold", "Purple" };

    public const string Prompt = """
        Look at this photo for a car-selling website and identify the vehicle.
        - is_car: false if the photo does not clearly show a car.
        - make and model: the brand and model as written on badges or recognised from the design, e.g. "Toyota" / "Land Cruiser".
          Use "" if you can't tell.
        - year: your best estimate of the model year from the design generation, or 0 if unsure.
        - body_type: SUV, Sedan, Hatchback, Coupe, Convertible, Pickup or Van.
        - fuel: "Electric" only if it is clearly an electric model (e.g. Tesla) or has EV badges, otherwise "unknown".
        - seats: typical number of seats of this model, or 0 if unsure.
        - color: the main body colour.
        - confidence: high if badges or a very distinctive design make the model certain, medium if likely, low if guessing.
        """;

    public static JsonObject Schema(IReadOnlyList<string> makes)
    {
        static JsonObject Enum(IEnumerable<string> v) => new() { ["type"] = "string", ["enum"] = new JsonArray(v.Select(x => (JsonNode)x).ToArray()) };
        var properties = new JsonObject
        {
            ["is_car"] = new JsonObject { ["type"] = "boolean" },
            ["make"] = new JsonObject { ["type"] = "string" },
            ["model"] = new JsonObject { ["type"] = "string" },
            ["year"] = new JsonObject { ["type"] = "integer" },
            ["body_type"] = Enum(System.Enum.GetNames<BodyType>()),
            ["fuel"] = Enum(new[] { "Electric", "unknown" }),
            ["seats"] = new JsonObject { ["type"] = "integer" },
            ["color"] = Enum(Colors),
            ["confidence"] = Enum(new[] { "high", "medium", "low" }),
        };
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray(properties.Select(p => (JsonNode)p.Key).ToArray()),
            ["additionalProperties"] = false,
        };
    }

    /// <summary>Checks every value from the model; anything implausible is dropped rather than shown to the admin.</summary>
    public static PhotoFacts ToFacts(string json, IReadOnlyList<string> knownMakes)
    {
        JsonElement r;
        try { r = JsonDocument.Parse(json).RootElement.Clone(); }
        catch (JsonException ex) { throw new AdminAiUnavailableException("The AI returned an invalid answer. Please try again.", ex); }

        string? Str(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString()?.Trim() is { Length: > 0 } s ? s : null;
        int? Int(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) && i > 0 ? i : null;

        var isCar = !r.TryGetProperty("is_car", out var c) || c.ValueKind != JsonValueKind.False;
        var confidence = Str("confidence") is "high" or "medium" or "low" ? Str("confidence")! : "low";
        if (!isCar)
            return new PhotoFacts(false, null, null, null, null, null, null, null, confidence, "The photo doesn't seem to show a car.");

        // Use the inventory's spelling of a known brand ("mercedes" -> "Mercedes-Benz"); accept other brands if they look like a name.
        var make = Str("make");
        if (make is not null)
        {
            make = knownMakes.FirstOrDefault(m => m.Equals(make, StringComparison.OrdinalIgnoreCase)
                                                  || m.StartsWith(make, StringComparison.OrdinalIgnoreCase)
                                                  || make.StartsWith(m, StringComparison.OrdinalIgnoreCase))
                   ?? (make.Length <= 30 && make.All(ch => char.IsLetter(ch) || ch is ' ' or '-') ? make : null);
        }
        var model = Str("model") is { Length: <= 40 } m2 && m2.Any(char.IsLetterOrDigit) ? m2 : null;
        if (make is not null && model is not null && model.StartsWith(make, StringComparison.OrdinalIgnoreCase))
            model = model[make.Length..].Trim(); // "Toyota Corolla" -> "Corolla"

        var year = Int("year") is { } y && y >= 1990 && y <= DateTime.Today.Year + 1 ? y : (int?)null;
        var seats = Int("seats") is { } s && s is >= 2 and <= 9 ? s : (int?)null;
        var body = System.Enum.TryParse<BodyType>(Str("body_type"), true, out var b) ? b.ToString() : null;
        var color = Colors.FirstOrDefault(col => col.Equals(Str("color"), StringComparison.OrdinalIgnoreCase));
        // Vision models often call any modern car "electric"; accept it only for brands/models that are known EVs.
        var fuel = Str("fuel") == "Electric" && IsKnownElectric(make, model) ? "Electric" : null;

        // A low-confidence guess of the exact model or year is more likely to mislead than help.
        if (confidence == "low") { model = null; year = null; }

        return new PhotoFacts(true, make, string.IsNullOrEmpty(model) ? null : model, year, body, fuel, seats, color, confidence,
            confidence == "low" ? "The car wasn't recognised with certainty; only the general details were filled in." : null);
    }

    private static readonly string[] ElectricBrands = new[] { "Tesla", "Polestar", "Rivian", "Lucid", "BYD" };
    private static readonly string[] ElectricModels =
        new[] { "Taycan", "Leaf", "Ariya", "Ioniq", "EV6", "EV9", "e-tron", "ID.3", "ID.4", "ID.Buzz", "i3", "i4", "i7", "iX", "EQA", "EQB", "EQC", "EQE", "EQS", "Bolt", "Mach-E", "Lightning", "bZ4X", "Zoe", "Kona Electric" };

    private static bool IsKnownElectric(string? make, string? model) =>
        (make is not null && ElectricBrands.Contains(make, StringComparer.OrdinalIgnoreCase)) ||
        (model is not null && ElectricModels.Any(m => model.Contains(m, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Accepts only real JPEG, PNG, WEBP or GIF data (checked by the file signature, not the name).</summary>
    public static string? DetectMediaType(byte[] data)
    {
        if (data.Length > 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF) return "image/jpeg";
        if (data.Length > 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47) return "image/png";
        if (data.Length > 12 && data[0] == 'R' && data[1] == 'I' && data[2] == 'F' && data[3] == 'F' && data[8] == 'W' && data[9] == 'E' && data[10] == 'B' && data[11] == 'P') return "image/webp";
        if (data.Length > 6 && data[0] == 'G' && data[1] == 'I' && data[2] == 'F') return "image/gif";
        return null;
    }
}
