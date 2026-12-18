using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using CarSellingAndRental.Services.Purchases;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Areas.Admin.Controllers;

public class CarsController : AdminControllerBase
{
    // .jfif is a JPEG file with another name (Windows often saves downloaded photos this way).
    private static readonly string[] AllowedImageExtensions = new[] { ".jpg", ".jpeg", ".jfif", ".png", ".webp", ".gif" };
    private const long MaxImageBytes = 5 * 1024 * 1024;

    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly IStringLocalizer<SharedResource> _l;
    private readonly PurchaseWorkflow _purchases;

    public CarsController(ApplicationDbContext db, IWebHostEnvironment env, IStringLocalizer<SharedResource> localizer, PurchaseWorkflow purchases)
    {
        _db = db;
        _env = env;
        _l = localizer;
        _purchases = purchases;
    }

    public async Task<IActionResult> Index(string? q)
    {
        var query = _db.Cars.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(c => c.Make.ToLower().Contains(term) || c.Model.ToLower().Contains(term));
        }
        ViewData["Q"] = q;
        return View(await query.OrderByDescending(c => c.CreatedAt).ToListAsync());
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new CarFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CarFormViewModel model)
    {
        ValidateCar(model);
        if (!ModelState.IsValid) return View("Form", model);

        if (model.ImageFile is not null)
            model.Car.ImageUrl = await SaveImageAsync(model.ImageFile);

        model.Car.Id = 0;
        model.Car.CreatedAt = DateTime.UtcNow;
        _db.Cars.Add(model.Car);
        await _db.SaveChangesAsync();

        TempData["Success"] = _l["{0} was added.", model.Car.Title].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var car = await _db.Cars.FindAsync(id);
        if (car is null) return NotFound();
        return View("Form", new CarFormViewModel { Car = car });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CarFormViewModel model)
    {
        var car = await _db.Cars.FindAsync(id);
        if (car is null) return NotFound();

        ValidateCar(model);
        // A sold car stays off the website: the "visible" switch can't bring it back.
        if (model.Car.IsAvailable && await _purchases.FindSaleAsync(id) is { } sale)
            ModelState.AddModelError(string.Empty, _l[PurchaseWorkflow.SaleBlocksShowingKey(sale), car.Title].Value);
        if (!ModelState.IsValid)
        {
            model.Car.Id = id;
            return View("Form", model);
        }

        var input = model.Car;
        car.Make = input.Make;
        car.Model = input.Model;
        car.Year = input.Year;
        car.ListingType = input.ListingType;
        car.Price = input.IsForSale ? input.Price : null;
        car.DailyRate = input.IsForRent ? input.DailyRate : null;
        car.Mileage = input.Mileage;
        car.FuelType = input.FuelType;
        car.Transmission = input.Transmission;
        car.BodyType = input.BodyType;
        car.Seats = input.Seats;
        car.Color = input.Color;
        car.Description = input.Description;
        car.IsAvailable = input.IsAvailable;
        car.IsFeatured = input.IsFeatured;

        if (model.ImageFile is not null)
        {
            DeleteUploadedImage(car.ImageUrl);
            car.ImageUrl = await SaveImageAsync(model.ImageFile);
        }
        else if (input.ImageUrl != car.ImageUrl)
        {
            DeleteUploadedImage(car.ImageUrl);
            car.ImageUrl = input.ImageUrl;
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = _l["{0} was updated.", car.Title].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var car = await _db.Cars.FindAsync(id);
        if (car is null) return NotFound();

        DeleteUploadedImage(car.ImageUrl);
        _db.Cars.Remove(car);
        await _db.SaveChangesAsync();

        TempData["Success"] = _l["{0} was deleted.", car.Title].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAvailability(int id)
    {
        var car = await _db.Cars.FindAsync(id);
        if (car is null) return NotFound();

        if (!car.IsAvailable && await _purchases.FindSaleAsync(id) is { } sale)
        {
            TempData["Error"] = _l[PurchaseWorkflow.SaleBlocksShowingKey(sale), car.Title].Value;
            return RedirectToAction(nameof(Index));
        }
        car.IsAvailable = !car.IsAvailable;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private void ValidateCar(CarFormViewModel model)
    {
        var car = model.Car;
        if (car.IsForSale && car.Price is null or <= 0)
            ModelState.AddModelError("Car.Price", _l["A sale price is required for cars listed for sale."]);
        if (car.IsForRent && car.DailyRate is null or <= 0)
            ModelState.AddModelError("Car.DailyRate", _l["A daily rate is required for cars listed for rent."]);

        if (model.ImageFile is { } file)
        {
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedImageExtensions.Contains(ext))
                ModelState.AddModelError(nameof(model.ImageFile), _l["Only JPG, JFIF, PNG, WEBP or GIF images are allowed."]);
            if (file.Length > MaxImageBytes)
                ModelState.AddModelError(nameof(model.ImageFile), _l["Images must be 5 MB or smaller."]);
        }
    }

    private async Task<string> SaveImageAsync(IFormFile file)
    {
        var folder = Path.Combine(_env.WebRootPath, "uploads", "cars");
        Directory.CreateDirectory(folder);

        // JFIF photos are saved as .jpg so every browser and server treats them as normal JPEG images.
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant() is ".jfif" ? ".jpg" : Path.GetExtension(file.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{extension}";
        await using var stream = System.IO.File.Create(Path.Combine(folder, fileName));
        await file.CopyToAsync(stream);
        return $"/uploads/cars/{fileName}";
    }

    private void DeleteUploadedImage(string? url)
    {
        if (string.IsNullOrEmpty(url) || !url.StartsWith("/uploads/cars/")) return;

        var path = Path.Combine(_env.WebRootPath, "uploads", "cars", Path.GetFileName(url));
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }
}
