using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using CarSellingAndRental.Services.SmartSearch;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CarSellingAndRental.Controllers;

public class CarsController : Controller
{
    private const int PageSize = 9;
    private const int MaxSmartSearchesPerHour = 60;
    private readonly ApplicationDbContext _db;

    public CarsController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(CarFilterViewModel filter)
    {
        var query = _db.Cars.Where(c => c.IsAvailable);

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = filter.Q.Trim().ToLower();
            query = query.Where(c => c.Make.ToLower().Contains(q) || c.Model.ToLower().Contains(q));
        }
        if (!string.IsNullOrWhiteSpace(filter.Make))
            query = query.Where(c => c.Make == filter.Make);

        // "Both" listings show up under both Sale and Rent filters.
        if (filter.Type == ListingType.Sale)
            query = query.Where(c => c.ListingType != ListingType.Rent);
        else if (filter.Type == ListingType.Rent)
            query = query.Where(c => c.ListingType != ListingType.Sale);

        if (filter.Body.HasValue) query = query.Where(c => c.BodyType == filter.Body);
        if (filter.Fuel.HasValue) query = query.Where(c => c.FuelType == filter.Fuel);
        if (filter.Transmission.HasValue) query = query.Where(c => c.Transmission == filter.Transmission);
        if (filter.MinSeats.HasValue) query = query.Where(c => c.Seats >= filter.MinSeats);
        // Only the asked color: "White" also matches cars saved as "white", "Pearl" or "أبيض".
        if (!string.IsNullOrWhiteSpace(filter.Color))
        {
            filter.Color = CarColors.Canonical(filter.Color) ?? filter.Color.Trim();
            var spellings = CarColors.StoredSpellings(filter.Color);
            query = query.Where(c => c.Color != null && spellings.Contains(c.Color.Trim().ToLower()));
        }

        // Price filters apply to the daily rate when browsing rentals, otherwise the sale price.
        var byRate = filter.Type == ListingType.Rent;
        if (filter.MinPrice.HasValue)
            query = byRate ? query.Where(c => c.DailyRate >= filter.MinPrice) : query.Where(c => c.Price >= filter.MinPrice);
        if (filter.MaxPrice.HasValue)
            query = byRate ? query.Where(c => c.DailyRate <= filter.MaxPrice) : query.Where(c => c.Price <= filter.MaxPrice);

        query = filter.Sort switch
        {
            "price_asc" => byRate ? query.OrderBy(c => c.DailyRate) : query.OrderBy(c => c.Price ?? c.DailyRate),
            "price_desc" => byRate ? query.OrderByDescending(c => c.DailyRate) : query.OrderByDescending(c => c.Price ?? c.DailyRate),
            "year" => query.OrderByDescending(c => c.Year),
            "mileage" => query.OrderBy(c => c.Mileage),
            _ => query.OrderByDescending(c => c.CreatedAt)
        };

        filter.TotalCount = await query.CountAsync();
        filter.TotalPages = Math.Max(1, (int)Math.Ceiling(filter.TotalCount / (double)PageSize));
        filter.Page = Math.Clamp(filter.Page, 1, filter.TotalPages);
        filter.Cars = await query.Skip((filter.Page - 1) * PageSize).Take(PageSize).ToListAsync();
        filter.Makes = await _db.Cars.Where(c => c.IsAvailable).Select(c => c.Make).Distinct().OrderBy(m => m).ToListAsync();

        return View(filter);
    }

    // AI smart search: the sentence becomes normal filters, so the results page, paging and the filter form all keep working.
    [HttpGet]
    public async Task<IActionResult> Smart(string? text, [FromServices] ISmartSearchParser parser,
        [FromServices] IMemoryCache cache, [FromServices] ILogger<CarsController> logger, CancellationToken ct)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return RedirectToAction(nameof(Index));
        if (text.Length > SmartSearchForm.MaxTextLength) text = text[..SmartSearchForm.MaxTextLength];

        var cars = await _db.Cars.Where(c => c.IsAvailable).Select(c => new CarName(c.Make, c.Model)).Distinct().ToListAsync(ct);
        var context = new SmartSearchContext(cars.Select(c => c.Make).Distinct().Order().ToList(), cars);

        var rateKey = $"smart-search-rate:{HttpContext.Connection.RemoteIpAddress}";
        var count = cache.GetOrCreate(rateKey, e => { e.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1); return new int[1]; })!;

        CarFilterViewModel f;
        try
        {
            if (Interlocked.Increment(ref count[0]) > MaxSmartSearchesPerHour)
                throw new SmartSearchUnavailableException("Too many AI searches from this visitor.");
            f = await parser.ParseAsync(text, context, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The visitor left before the AI finished: nobody is waiting for the results.
            return new EmptyResult();
        }
        catch (SmartSearchUnavailableException ex)
        {
            // Without the AI the keyword rules still understand most searches.
            logger.LogWarning(ex, "AI smart search unavailable, using keyword rules only");
            f = SmartSearchRules.Extract(text, context);
            f.AiFailed = true;
        }

        return RedirectToAction(nameof(Index), new
        {
            ai = f.Ai, aiFailed = f.AiFailed ? true : (bool?)null, q = f.Q, make = f.Make, type = f.Type, body = f.Body, fuel = f.Fuel,
            transmission = f.Transmission, minSeats = f.MinSeats, color = f.Color, minPrice = f.MinPrice, maxPrice = f.MaxPrice, sort = f.Sort,
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var car = await _db.Cars.FindAsync(id);
        if (car is null) return NotFound();

        var similar = await _db.Cars
            .Where(c => c.Id != id && c.IsAvailable && (c.BodyType == car.BodyType || c.Make == car.Make))
            .OrderByDescending(c => c.Make == car.Make)
            .Take(3)
            .ToListAsync();

        return View(new CarDetailsViewModel { Car = car, SimilarCars = similar });
    }
}
