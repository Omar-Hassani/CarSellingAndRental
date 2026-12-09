using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace CarSellingAndRental.Models;

public class CarFilterViewModel
{
    public string? Q { get; set; }
    public string? Make { get; set; }
    public ListingType? Type { get; set; }
    public BodyType? Body { get; set; }
    public FuelType? Fuel { get; set; }
    public TransmissionType? Transmission { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int? MinSeats { get; set; }
    public string Sort { get; set; } = "newest";
    public int Page { get; set; } = 1;

    /// <summary>The sentence typed into AI smart search, shown above the results it produced.</summary>
    public string? Ai { get; set; }
    /// <summary>Set when AI smart search couldn't run (for example the local model isn't started).</summary>
    public bool AiFailed { get; set; }

    public List<Car> Cars { get; set; } = new();
    public List<string> Makes { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}

public class HomeViewModel
{
    public List<Car> FeaturedCars { get; set; } = new();
    public List<Car> RentalCars { get; set; } = new();
    public List<string> Makes { get; set; } = new();
    public int CarsForSale { get; set; }
    public int CarsForRent { get; set; }
    public int HappyCustomers { get; set; }
}

public class CarDetailsViewModel
{
    public Car Car { get; set; } = null!;
    public List<Car> SimilarCars { get; set; } = new();
}

public class RentalCreateViewModel
{
    public int CarId { get; set; }
    public Car? Car { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "Pick-up Date")]
    public DateTime StartDate { get; set; } = DateTime.Today.AddDays(1);

    [Required, DataType(DataType.Date), Display(Name = "Return Date")]
    public DateTime EndDate { get; set; } = DateTime.Today.AddDays(4);

    [StringLength(500)]
    public string? Notes { get; set; }
}

public class PurchaseCreateViewModel
{
    public int CarId { get; set; }
    public Car? Car { get; set; }

    [Required, Phone, StringLength(30), Display(Name = "Phone Number")]
    public string Phone { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Message { get; set; }
}

public class CarFormViewModel
{
    public Car Car { get; set; } = new();

    [Display(Name = "Upload Image")]
    public IFormFile? ImageFile { get; set; }
}

public class RegisterViewModel
{
    [Required, StringLength(100), Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Phone, Display(Name = "Phone Number")]
    public string? PhoneNumber { get; set; }

    [Required, StringLength(100, MinimumLength = 6), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "Confirm Password")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class ProfileViewModel
{
    [Required, StringLength(100), Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    [Phone, Display(Name = "Phone Number")]
    public string? PhoneNumber { get; set; }

    public DateTime JoinedAt { get; set; }
    public int RentalCount { get; set; }
    public int PurchaseCount { get; set; }
}

public class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password), Display(Name = "Current Password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 6), DataType(DataType.Password), Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "Confirm New Password")]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}

public class AdminDashboardViewModel
{
    public int TotalCars { get; set; }
    public int AvailableCars { get; set; }
    public int TotalUsers { get; set; }
    public int PendingRentals { get; set; }
    public int PendingPurchases { get; set; }
    public int UnreadMessages { get; set; }
    public decimal RentalRevenue { get; set; }
    public decimal SalesRevenue { get; set; }
    public List<Rental> RecentRentals { get; set; } = new();
    public List<PurchaseRequest> RecentPurchases { get; set; } = new();
}
