using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Car> Cars => Set<Car>();
    public DbSet<Rental> Rentals => Set<Rental>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<RentalPayment> RentalPayments => Set<RentalPayment>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite cannot order, compare or sum decimals; store them as REAL.
        if (Database.IsSqlite())
        {
            configurationBuilder.Properties<decimal>().HaveConversion<double>();
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Car>(e =>
        {
            e.Property(c => c.ListingType).HasConversion<string>();
            e.Property(c => c.FuelType).HasConversion<string>();
            e.Property(c => c.Transmission).HasConversion<string>();
            e.Property(c => c.BodyType).HasConversion<string>();
            e.HasIndex(c => c.Make);
        });

        builder.Entity<Rental>(e =>
        {
            e.Property(r => r.Status).HasConversion<string>();
            e.HasOne(r => r.Car).WithMany(c => c.Rentals).HasForeignKey(r => r.CarId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PurchaseRequest>(e =>
        {
            e.Property(p => p.Status).HasConversion<string>();
            e.HasOne(p => p.Car).WithMany(c => c.PurchaseRequests).HasForeignKey(p => p.CarId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Payment>(e =>
        {
            e.Property(p => p.Status).HasConversion<string>();
            e.Property(p => p.TransactionId).HasMaxLength(40);
            e.Property(p => p.CardBrand).HasMaxLength(20);
            e.Property(p => p.CardLast4).HasMaxLength(4);
            e.Property(p => p.CardHolder).HasMaxLength(100);
            e.HasOne(p => p.PurchaseRequest).WithOne(r => r.Payment).HasForeignKey<Payment>(p => p.PurchaseRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(p => p.TransactionId).IsUnique();
        });

        builder.Entity<RentalPayment>(e =>
        {
            e.Property(p => p.Status).HasConversion<string>();
            e.Property(p => p.TransactionId).HasMaxLength(40);
            e.Property(p => p.CardBrand).HasMaxLength(20);
            e.Property(p => p.CardLast4).HasMaxLength(4);
            e.Property(p => p.CardHolder).HasMaxLength(100);
            e.HasOne(p => p.Rental).WithOne(r => r.Payment).HasForeignKey<RentalPayment>(p => p.RentalId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(p => p.TransactionId).IsUnique();
        });

        builder.Entity<Notification>(e =>
        {
            e.Property(n => n.Key).HasMaxLength(300);
            e.Property(n => n.Icon).HasMaxLength(40);
            e.Property(n => n.Link).HasMaxLength(300);
            e.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(n => new { n.UserId, n.IsRead });
        });
    }
}
