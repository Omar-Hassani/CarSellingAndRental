using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarSellingAndRental.Models;

public class PurchaseRequest
{
    public int Id { get; set; }

    public int CarId { get; set; }
    public Car? Car { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    [Column(TypeName = "decimal(18,2)"), Display(Name = "Price")]
    public decimal OfferPrice { get; set; }

    [Required, Phone, StringLength(30)]
    public string Phone { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Message { get; set; }

    public PurchaseStatus Status { get; set; } = PurchaseStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>The deposit paid with the request (null for requests sent before online payment existed).</summary>
    public Payment? Payment { get; set; }
}
