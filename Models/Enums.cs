using System.ComponentModel.DataAnnotations;

namespace CarSellingAndRental.Models;

public enum ListingType
{
    [Display(Name = "For Sale")] Sale,
    [Display(Name = "For Rent")] Rent,
    [Display(Name = "Sale & Rent")] Both
}

public enum FuelType { Petrol, Diesel, Hybrid, Electric }

public enum TransmissionType { Automatic, Manual }

public enum BodyType { Sedan, SUV, Hatchback, Coupe, Convertible, Pickup, Van }

public enum RentalStatus { Pending, Confirmed, Completed, Cancelled }

public enum PurchaseStatus { Pending, Accepted, Rejected, Completed }
