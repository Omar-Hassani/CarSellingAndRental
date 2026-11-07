using System.Diagnostics;
using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var available = _db.Cars.Where(c => c.IsAvailable);

        var model = new HomeViewModel
        {
            FeaturedCars = await available
                .Where(c => c.IsFeatured && c.ListingType != ListingType.Rent)
                .OrderByDescending(c => c.CreatedAt).Take(6).ToListAsync(),
            RentalCars = await available
                .Where(c => c.ListingType != ListingType.Sale)
                .OrderBy(c => c.DailyRate).Take(4).ToListAsync(),
            Makes = await available.Select(c => c.Make).Distinct().OrderBy(m => m).ToListAsync(),
            CarsForSale = await available.CountAsync(c => c.ListingType != ListingType.Rent),
            CarsForRent = await available.CountAsync(c => c.ListingType != ListingType.Sale),
            HappyCustomers = await _db.Users.CountAsync()
        };

        return View(model);
    }

    public IActionResult About() => View();

    [HttpGet]
    public IActionResult Contact() => View(new ContactMessage());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Contact(ContactMessage model)
    {
        if (!ModelState.IsValid) return View(model);

        model.Id = 0;
        model.IsRead = false;
        model.CreatedAt = DateTime.UtcNow;
        _db.ContactMessages.Add(model);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Thanks for reaching out! Our team will get back to you shortly.";
        return RedirectToAction(nameof(Contact));
    }

    public IActionResult Privacy() => View();

    public IActionResult Credits() => View();

    [Route("Home/StatusCode/{code:int}")]
    public IActionResult HttpStatus(int code)
    {
        ViewData["Code"] = code;
        return View("StatusCode");
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
