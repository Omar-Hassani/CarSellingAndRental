using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarSellingAndRental.Models;

public class Rental
{
    public int Id { get; set; }

    public int CarId { get; set; }
    public Car? Car { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    [DataType(DataType.Date), Display(Name = "Pick-up Date")]
    public DateTime StartDate { get; set; }

    [DataType(DataType.Date), Display(Name = "Return Date")]
    public DateTime EndDate { get; set; }

    [Column(TypeName = "decimal(18,2)"), Display(Name = "Total")]
    public decimal TotalPrice { get; set; }

    public RentalStatus Status { get; set; } = RentalStatus.Pending;

    [StringLength(500)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [NotMapped]
    public int Days => Math.Max(1, (EndDate.Date - StartDate.Date).Days);
}
