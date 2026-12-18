using CarSellingAndRental.Services.SmartSearch;
using CarSellingAndRental.Helpers;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Services.Assistant;

/// <summary>
/// The functions the AI assistant can call. Each one reads live data from the database,
/// so the assistant only ever talks about real cars, prices and availability.
/// </summary>
public class CarAssistantTools
{
    private const int MaxRentalDays = 90;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = SnakeCaseLowerNamingPolicy.Instance };

    private readonly ApplicationDbContext _db;

    public CarAssistantTools(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>Car IDs returned by tools during the current request, used to show car cards in the chat.</summary>
    public HashSet<int> MentionedCarIds { get; } = new();

    /// <summary>
    /// Set when a search for a color found nothing: the exact sentence to tell the customer ("لا توجد لدينا BMW بلون أحمر").
    /// It is written here, not by the model, so the brand and color in it are always the ones searched for.
    /// </summary>
    public string? NoMatchReply { get; private set; }

    /// <summary>A tool definition that doesn't depend on any AI provider.</summary>
    public record ToolSpec(string Name, string Description, Dictionary<string, object> Properties, string[] Required);

    public static readonly IReadOnlyList<ToolSpec> Specs =
    new ToolSpec[] {
        new("search_cars",
            "Search the cars currently available on CarHub. Use it whenever the customer asks what cars exist, wants recommendations, " +
            "or describes needs (budget, family size, fuel, gearbox, body type, color). All filters are optional. Prices are in USD. " +
            "If the customer names a color, pass it in color; when total_matches is 0, tell them plainly that this car is not available in that color. " +
            "For rentals, filter by max_daily_rate; for buying, filter by max_price.",
            new()
            {
                ["listing"] = new { type = "string", @enum = new[] { "sale", "rent", "any" }, description = "sale = cars to buy, rent = cars to rent, any = both (default)" },
                ["make"] = new { type = "string", description = "Brand, e.g. Toyota, BMW" },
                ["text"] = new { type = "string", description = "Free text matched against make and model, e.g. 'Camry' or 'Land Cruiser'" },
                ["body_type"] = new { type = "string", @enum = Enum.GetNames<BodyType>() },
                ["fuel"] = new { type = "string", @enum = Enum.GetNames<FuelType>() },
                ["transmission"] = new { type = "string", @enum = Enum.GetNames<TransmissionType>() },
                ["min_seats"] = new { type = "integer", description = "Minimum number of seats" },
                ["color"] = new { type = "string", description = "Color in English, e.g. White, Black, Red, Silver, Grey, Blue (Arabic names also work: أبيض، أحمر)" },
                ["max_price"] = new { type = "number", description = "Maximum sale price in USD" },
                ["max_daily_rate"] = new { type = "number", description = "Maximum rental price per day in USD" },
                ["sort"] = new { type = "string", @enum = new[] { "price_low", "price_high", "newest", "lowest_mileage" } },
                ["limit"] = new { type = "integer", description = "How many cars to return, 1-10 (default 6)" },
            },
            Array.Empty<string>()),
        new("get_car_details",
            "Get the full details and description of one car. Pass car_id if you know it from earlier results, otherwise car_name (e.g. \"Kia Rio\"). Never guess an id.",
            CarRef(),
            Array.Empty<string>()),
        new("check_rental_availability",
            "Check whether a rental car is free between two dates and calculate the exact total price. " +
            "Always call this before telling a customer that a car is available or how much a rental costs. Dates are yyyy-MM-dd. " +
            "Pass car_id if you know it from earlier results, otherwise car_name (e.g. \"Kia Rio\"). Never guess an id.",
            new(CarRef())
            {
                ["pickup_date"] = new { type = "string", description = "yyyy-MM-dd" },
                ["return_date"] = new { type = "string", description = "yyyy-MM-dd" },
            },
            new[] { "pickup_date", "return_date" }),
        new("get_inventory_overview",
            "Summary of the whole inventory: how many cars are for sale and for rent, available brands and body types, and price ranges. " +
            "Use it for general questions like 'what do you have?'.",
            new(),
            Array.Empty<string>()),
    };

    // A car can be referred to by id (from earlier results) or by name - small models often can't chain search -> id.
    private static Dictionary<string, object> CarRef() => new()
    {
        ["car_id"] = new { type = "integer", description = "Id from earlier tool results (optional)" },
        ["car_name"] = new { type = "string", description = "Make and model, e.g. \"Toyota Camry\" (use when you don't know the id)" },
    };

    /// <summary>The tools in the Ollama / OpenAI function-calling format.</summary>
    public static JsonArray ForOllama() => new(Specs
        .Select(s => (JsonNode)new JsonObject
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = s.Name,
                ["description"] = s.Description,
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = JsonSerializer.SerializeToNode(s.Properties),
                    ["required"] = JsonSerializer.SerializeToNode(s.Required),
                },
            },
        })
        .ToArray());

    /// <summary>Runs one tool call and returns its result as JSON text for the model.</summary>
    public async Task<(string Result, bool IsError)> ExecuteAsync(string name, IReadOnlyDictionary<string, JsonElement> input)
    {
        try
        {
            object result = name switch
            {
                "search_cars" => await SearchCarsAsync(input),
                "get_car_details" => await GetCarDetailsAsync(input),
                "check_rental_availability" => await CheckAvailabilityAsync(input),
                "get_inventory_overview" => await GetInventoryOverviewAsync(),
                _ => throw new ToolInputException($"Unknown tool '{name}'."),
            };
            return (JsonSerializer.Serialize(result, JsonOptions), false);
        }
        catch (ToolInputException ex)
        {
            return (ex.Message, true);
        }
    }

    private async Task<object> SearchCarsAsync(IReadOnlyDictionary<string, JsonElement> input)
    {
        var query = _db.Cars.Where(c => c.IsAvailable);

        var listing = GetString(input, "listing")?.ToLowerInvariant();
        if (listing == "sale") query = query.Where(c => c.ListingType != ListingType.Rent);
        else if (listing == "rent") query = query.Where(c => c.ListingType != ListingType.Sale);

        if (GetString(input, "make") is { } make)
            query = query.Where(c => c.Make.ToLower().Contains(make.ToLower()));
        if (GetString(input, "text") is { } text)
            query = query.Where(c => (c.Make + " " + c.Model).ToLower().Contains(text.ToLower()));
        if (GetEnum<BodyType>(input, "body_type") is { } body) query = query.Where(c => c.BodyType == body);
        if (GetEnum<FuelType>(input, "fuel") is { } fuel) query = query.Where(c => c.FuelType == fuel);
        if (GetEnum<TransmissionType>(input, "transmission") is { } gearbox) query = query.Where(c => c.Transmission == gearbox);
        if (GetInt(input, "min_seats") is { } seats) query = query.Where(c => c.Seats >= seats);
        var color = GetString(input, "color");
        if (color is not null)
        {
            var spellings = CarColors.StoredSpellings(color);
            query = query.Where(c => c.Color != null && spellings.Contains(c.Color.Trim().ToLower()));
        }
        if (GetDecimal(input, "max_price") is { } maxPrice) query = query.Where(c => c.Price != null && c.Price <= maxPrice);
        if (GetDecimal(input, "max_daily_rate") is { } maxRate) query = query.Where(c => c.DailyRate != null && c.DailyRate <= maxRate);

        var byRate = listing == "rent";
        query = GetString(input, "sort") switch
        {
            "price_low" => byRate ? query.OrderBy(c => c.DailyRate) : query.OrderBy(c => c.Price ?? c.DailyRate),
            "price_high" => byRate ? query.OrderByDescending(c => c.DailyRate) : query.OrderByDescending(c => c.Price ?? c.DailyRate),
            "lowest_mileage" => query.OrderBy(c => c.Mileage),
            _ => query.OrderByDescending(c => c.Year),
        };

        var limit = Math.Clamp(GetInt(input, "limit") ?? 6, 1, 10);
        var total = await query.CountAsync();
        var cars = await query.Take(limit).ToListAsync();
        cars.ForEach(c => MentionedCarIds.Add(c.Id));

        // An explicit note, so the model says "not available in that color" instead of offering other colors as if they matched.
        string? note = null;
        if (total == 0 && color is not null)
        {
            note = $"No available car matches these filters in the color {CarColors.Canonical(color) ?? color}. Tell the customer it is not available in that color; do not present cars of other colors as a match.";
            var arabic = Languages.IsArabic;
            var name = string.Join(' ', new[] { GetString(input, "make"), GetString(input, "text") }
                .Where(x => x is not null).Distinct(StringComparer.OrdinalIgnoreCase));
            if (name.Length == 0) name = arabic ? "سيارة" : "a car";
            NoMatchReply = arabic
                ? $"عذراً، لا توجد لدينا {name} بلون {CarColors.Display(color, true)} حالياً. هل تريد أن أعرض لك الألوان المتوفرة؟"
                : $"Sorry, we don't have {name} in {CarColors.Display(color, false)} right now. Would you like to see the colors we do have?";
        }
        return new { total_matches = total, returned = cars.Count, cars = cars.Select(Summary), note };
    }

    private async Task<object> GetCarDetailsAsync(IReadOnlyDictionary<string, JsonElement> input)
    {
        var car = await FindCarAsync(input);
        MentionedCarIds.Add(car.Id);

        return new
        {
            car = Summary(car),
            description = car.Description,
            available = car.IsAvailable,
            note = car.IsAvailable ? null : "This car is no longer available (sold or hidden).",
        };
    }

    private async Task<object> CheckAvailabilityAsync(IReadOnlyDictionary<string, JsonElement> input)
    {
        var start = GetDate(input, "pickup_date");
        var end = GetDate(input, "return_date");

        var car = await FindCarAsync(input);
        var id = car.Id;
        MentionedCarIds.Add(id);

        if (!car.IsAvailable || !car.IsForRent || car.DailyRate is null)
            return new { car_id = id, available = false, reason = "This car is not offered for rent." };
        if (start < DateTime.Today)
            return new { car_id = id, available = false, reason = "The pick-up date is in the past." };
        if (end <= start)
            return new { car_id = id, available = false, reason = "The return date must be after the pick-up date." };
        if ((end - start).Days > MaxRentalDays)
            return new { car_id = id, available = false, reason = $"Rentals are limited to {MaxRentalDays} days." };

        // Same rule as the booking page: pending and confirmed bookings block the dates.
        var conflicts = await _db.Rentals
            .Where(r => r.CarId == id &&
                        (r.Status == RentalStatus.Pending || r.Status == RentalStatus.Confirmed || r.Status == RentalStatus.Completed) &&
                        r.StartDate < end && start < r.EndDate)
            .OrderBy(r => r.StartDate)
            .Select(r => new { from = r.StartDate, to = r.EndDate })
            .ToListAsync();

        var days = (end - start).Days;
        return new
        {
            car_id = id,
            car = car.Title,
            available = conflicts.Count == 0,
            pickup_date = start.ToString("yyyy-MM-dd"),
            return_date = end.ToString("yyyy-MM-dd"),
            days,
            daily_rate_usd = car.DailyRate,
            total_price_usd = days * car.DailyRate.Value,
            booked_periods_overlapping = conflicts.Select(c => $"{c.from:yyyy-MM-dd} to {c.to:yyyy-MM-dd}"),
            booking_url = $"/Rentals/Create?carId={id}",
        };
    }

    // Finds the car by id, or by name when the model doesn't know the id.
    private async Task<Car> FindCarAsync(IReadOnlyDictionary<string, JsonElement> input)
    {
        var name = GetString(input, "car_name");
        if (GetInt(input, "car_id") is { } id && await _db.Cars.FindAsync(id) is { } byId &&
            (name is null || NameMatches(byId, name)))
            return byId;

        if (name is null)
            throw new ToolInputException("Car not found. Pass car_name (make and model, e.g. \"Kia Rio\") instead of guessing an id.");

        var matches = (await _db.Cars.Where(c => c.IsAvailable).ToListAsync()).Where(c => NameMatches(c, name)).ToList();
        return matches.Count switch
        {
            1 => matches[0],
            0 => throw new ToolInputException($"CarHub has no available car matching \"{name}\". Use search_cars to see similar cars."),
            _ => throw new ToolInputException("Several cars match. Ask the customer which one, or retry with car_id: " +
                                              string.Join("; ", matches.Select(c => $"{c.Title} (car_id {c.Id})"))),
        };
    }

    // Every word of the name must appear in "year make model" ("rio", "Kia Rio", "2021 Kia Rio" all match).
    private static bool NameMatches(Car car, string name)
    {
        var haystack = $"{car.Year} {car.Make} {car.Model}".ToLowerInvariant();
        return name.ToLowerInvariant()
            .Split(new[] { ' ', '-', ',' }, StringSplitOptions.RemoveEmptyEntries)
            .All(haystack.Contains);
    }

    private async Task<object> GetInventoryOverviewAsync()
    {
        var cars = await _db.Cars.Where(c => c.IsAvailable).ToListAsync();
        var forSale = cars.Where(c => c.IsForSale && c.Price.HasValue).ToList();
        var forRent = cars.Where(c => c.IsForRent && c.DailyRate.HasValue).ToList();

        return new
        {
            available_cars = cars.Count,
            for_sale = forSale.Count,
            for_rent = forRent.Count,
            sale_price_range_usd = forSale.Count == 0 ? null : new { min = forSale.Min(c => c.Price), max = forSale.Max(c => c.Price) },
            daily_rate_range_usd = forRent.Count == 0 ? null : new { min = forRent.Min(c => c.DailyRate), max = forRent.Max(c => c.DailyRate) },
            brands = cars.GroupBy(c => c.Make).OrderBy(g => g.Key).Select(g => new { make = g.Key, cars = g.Count() }),
            body_types = cars.GroupBy(c => c.BodyType).Select(g => new { body_type = g.Key.ToString(), cars = g.Count() }),
            fuel_types = cars.GroupBy(c => c.FuelType).Select(g => new
            {
                fuel = g.Key.ToString(),
                cars = g.Count(),
                examples = g.Take(3).Select(c => new { id = c.Id, title = c.Title, price_text = PriceText(c) }),
            }),
            transmissions = cars.GroupBy(c => c.Transmission).Select(g => new { transmission = g.Key.ToString(), cars = g.Count() }),
        };
    }

    private static object Summary(Car c) => new
    {
        id = c.Id,
        title = c.Title,
        listing = c.ListingType.ToString(),
        // Ready-made price line: small models copy it as-is instead of guessing a missing price.
        price_text = PriceText(c),
        sale_price_usd = c.IsForSale ? c.Price : null,
        daily_rate_usd = c.IsForRent ? c.DailyRate : null,
        mileage_km = c.Mileage,
        fuel = c.FuelType.ToString(),
        transmission = c.Transmission.ToString(),
        body_type = c.BodyType.ToString(),
        seats = c.Seats,
        color = c.Color,
        details_url = $"/Cars/Details/{c.Id}",
    };

    private static string PriceText(Car c)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var sale = c.IsForSale && c.Price is { } p ? string.Format(inv, "${0:N0}", p) : null;
        var rent = c.IsForRent && c.DailyRate is { } r ? string.Format(inv, "${0:N0}/day to rent", r) : null;
        return (sale, rent) switch
        {
            ({ }, { }) => $"{sale} (or {rent})",
            ({ }, null) => $"{sale} (for sale only, not for rent)",
            (null, { }) => $"{rent} (rent only, not for sale)",
            _ => "price on request",
        };
    }

    // Tool inputs come from the model; read them defensively (numbers may arrive as strings).
    private static string? GetString(IReadOnlyDictionary<string, JsonElement> input, string key) =>
        input.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString()!.Trim()
            : null;

    private static int? GetInt(IReadOnlyDictionary<string, JsonElement> input, string key)
    {
        if (!input.TryGetValue(key, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d)) return (int)d;
        return v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), out var i) ? i : null;
    }

    private static decimal? GetDecimal(IReadOnlyDictionary<string, JsonElement> input, string key)
    {
        if (!input.TryGetValue(key, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d)) return d;
        return v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var s) ? s : null;
    }

    private static T? GetEnum<T>(IReadOnlyDictionary<string, JsonElement> input, string key) where T : struct, Enum =>
        GetString(input, key) is { } s && Enum.TryParse<T>(s, ignoreCase: true, out var value) ? value : null;

    private static DateTime GetDate(IReadOnlyDictionary<string, JsonElement> input, string key) =>
        GetString(input, key) is { } s && DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.Date
            : throw new ToolInputException($"{key} must be a date in yyyy-MM-dd format.");

    private class ToolInputException : Exception
    {
        public ToolInputException(string message) : base(message) { }
    }
}
