using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarSellingAndRental.Models;

public class Car
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string Make { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string Model { get; set; } = string.Empty;

    [Range(1990, 2030)]
    public int Year { get; set; } = DateTime.Today.Year;

    [Display(Name = "Listing Type")]
    public ListingType ListingType { get; set; }

    [Display(Name = "Sale Price"), Column(TypeName = "decimal(18,2)"), Range(0, 10_000_000)]
    public decimal? Price { get; set; }

    [Display(Name = "Daily Rate"), Column(TypeName = "decimal(18,2)"), Range(0, 100_000)]
    public decimal? DailyRate { get; set; }

    [Range(0, 2_000_000)]
    public int Mileage { get; set; }

    [Display(Name = "Fuel")]
    public FuelType FuelType { get; set; }

    public TransmissionType Transmission { get; set; }

    [Display(Name = "Body Type")]
    public BodyType BodyType { get; set; }

    [Range(1, 15)]
    public int Seats { get; set; } = 5;

    [StringLength(30)]
    public string? Color { get; set; }

    [StringLength(2000)]
    public string? Description { get; set; }

    [Display(Name = "Image URL"), StringLength(500)]
    public string? ImageUrl { get; set; }

    [Display(Name = "Available")]
    public bool IsAvailable { get; set; } = true;

    [Display(Name = "Featured")]
    public bool IsFeatured { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Rental> Rentals { get; set; } = new List<Rental>();
    public ICollection<PurchaseRequest> PurchaseRequests { get; set; } = new List<PurchaseRequest>();

    [NotMapped]
    public string Title => $"{Year} {Make} {Model}";

    [NotMapped]
    public bool IsForSale => ListingType is ListingType.Sale or ListingType.Both;

    [NotMapped]
    public bool IsForRent => ListingType is ListingType.Rent or ListingType.Both;

    [NotMapped]
    public string DisplayImage => string.IsNullOrWhiteSpace(ImageUrl) ? "/images/car-placeholder.svg" : ImageUrl;
}
