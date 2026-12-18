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

// Completed = the customer picked up the car and paid the rest (final). Rejected = declined by the admin; Cancelled = by the customer or because the car was sold.
public enum RentalStatus { Pending, Confirmed, Completed, Cancelled, Rejected }

public enum PurchaseStatus { Pending, Accepted, Rejected, Completed, Withdrawn }
