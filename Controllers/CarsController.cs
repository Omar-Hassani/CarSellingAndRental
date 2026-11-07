using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Controllers;

public class CarsController : Controller
{
    private const int PageSize = 9;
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
