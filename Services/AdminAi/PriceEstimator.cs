using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Services.AdminAi;

public record Comparable(int Id, string Title, decimal Price, decimal AdjustedPrice, int SimilarityPercent);

public record PriceEstimate(string Kind, decimal Estimate, decimal Low, decimal High, string Confidence, IReadOnlyList<Comparable> Comparables);

/// <summary>
/// Suggests a sale price and a daily rate with k-nearest neighbours (KNN), a classic machine-learning method:
/// it finds the cars in the inventory most similar to this one, adjusts their prices for the difference in age and
/// mileage, and averages them - closer cars count more. No language model is involved, so it is fast and explainable.
/// </summary>
public class PriceEstimator
{
    private readonly ApplicationDbContext db;

    public PriceEstimator(ApplicationDbContext db)
    {
        this.db = db;
    }

    private const int K = 5;

    // How much each difference counts in the similarity distance.
    private const double AgeWeight = 1.0;        // per year
    private const double MileageWeight = 0.8;    // per 20,000 km
    private const double SeatsWeight = 0.5;      // per seat
    private const double BodyWeight = 3.0;       // different body type
    private const double MakeWeight = 1.5;       // different brand
    private const double ModelWeight = 2.0;      // different model (same model = the best comparison)
    private const double TierWeight = 8.0;       // per (log) difference in brand price level, e.g. Kia vs Porsche
    private const double FuelWeight = 1.0;       // different fuel
    private const double GearboxWeight = 0.5;    // different transmission

    public async Task<(PriceEstimate? Sale, PriceEstimate? Rent)> EstimateAsync(CarFacts facts, int? excludeId, CancellationToken ct)
    {
        var cars = await db.Cars.Where(c => c.Id != (excludeId ?? 0)).ToListAsync(ct);
        var target = Normalize(facts);

        var forSale = cars.Where(c => c.Price is > 0).Select(c => (c, c.Price!.Value)).ToList();
        var forRent = cars.Where(c => c.DailyRate is > 0).Select(c => (c, c.DailyRate!.Value)).ToList();
        var sale = Estimate("sale", target, forSale, BrandTiers(forSale), annualDepreciation: 0.08);
        var rent = Estimate("rent", target, forRent, BrandTiers(forRent), annualDepreciation: 0.04);
        return (sale, rent);
    }

    /// <summary>
    /// Learns each brand's price level from the inventory: its median price divided by the median of all cars
    /// (e.g. Porsche is about 3.0, Kia about 0.6). Brands that aren't in the inventory get the average level, 1.0.
    /// </summary>
    private static Dictionary<string, double> BrandTiers(List<(Car Car, decimal Price)> cars)
    {
        static double Median(IEnumerable<double> values)
        {
            var v = values.Order().ToList();
            return v.Count == 0 ? 0 : v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
        }
        var overall = Median(cars.Select(x => (double)x.Price));
        return overall <= 0
            ? new(StringComparer.OrdinalIgnoreCase)
            : cars.GroupBy(x => x.Car.Make, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => Median(g.Select(x => (double)x.Price)) / overall, StringComparer.OrdinalIgnoreCase);
    }

    private static PriceEstimate? Estimate(string kind, Target t, List<(Car Car, decimal Price)> candidates,
        Dictionary<string, double> tiers, double annualDepreciation)
    {
        var targetTier = t.Make is not null && tiers.TryGetValue(t.Make, out var tt) ? tt : 1.0;
        var nearest = candidates
            .Select(x => (x.Car, x.Price, Distance: Distance(t, x.Car, targetTier, tiers.GetValueOrDefault(x.Car.Make, 1.0))))
            .OrderBy(x => x.Distance)
            .Take(K)
            .ToList();
        if (nearest.Count == 0) return null;

        var comparables = nearest.Select(x =>
        {
            // A newer car or one with fewer kilometres is worth more, and vice versa.
            var years = x.Car.Year - t.Year;
            var factor = Math.Pow(1 - annualDepreciation, years);
            factor *= 1 + Math.Clamp((x.Car.Mileage - t.Mileage) / 10_000.0 * 0.005, -0.15, 0.15);
            var adjusted = RoundPrice((decimal)((double)x.Price * factor), kind);
            var similarity = (int)Math.Round(100 / (1 + x.Distance / 2));
            // Squared distance: the closest cars clearly dominate the average.
            return (Comparable: new Comparable(x.Car.Id, x.Car.Title, x.Price, adjusted, similarity), Weight: 1 / (x.Distance * x.Distance + 0.25));
        }).ToList();

        var totalWeight = comparables.Sum(c => c.Weight);
        var estimate = RoundPrice(comparables.Sum(c => c.Comparable.AdjustedPrice * (decimal)c.Weight) / (decimal)totalWeight, kind);
        // Confident when there is a very similar car and the comparable prices agree with each other.
        var best = nearest[0].Distance;
        var spread = (double)(comparables.Max(c => c.Comparable.AdjustedPrice) / Math.Max(1, comparables.Min(c => c.Comparable.AdjustedPrice)));
        var confidence = best < 1.2 && spread < 1.8 ? "High" : best < 2.2 && spread < 2.5 ? "Medium" : "Low";

        return new PriceEstimate(kind, estimate,
            comparables.Min(c => c.Comparable.AdjustedPrice), comparables.Max(c => c.Comparable.AdjustedPrice),
            confidence, comparables.Select(c => c.Comparable).ToList());
    }

    private static double Distance(Target t, Car c, double targetTier, double carTier)
    {
        double Sq(double d) => d * d;
        var d2 = AgeWeight * Sq(c.Year - t.Year)
                 + MileageWeight * Sq((c.Mileage - t.Mileage) / 20_000.0)
                 + SeatsWeight * Sq(c.Seats - t.Seats)
                 + (t.Body is { } body && c.BodyType != body ? BodyWeight : 0)
                 + (t.Make is { } make && !string.Equals(c.Make, make, StringComparison.OrdinalIgnoreCase) ? MakeWeight : 0)
                 + (t.Model is { } model && !string.Equals(c.Model, model, StringComparison.OrdinalIgnoreCase) ? ModelWeight : 0)
                 + TierWeight * Sq(Math.Log(targetTier) - Math.Log(carTier))
                 + (t.Fuel is { } fuel && c.FuelType != fuel ? FuelWeight : 0)
                 + (t.Gearbox is { } gearbox && c.Transmission != gearbox ? GearboxWeight : 0);
        return Math.Sqrt(d2);
    }

    // Sale prices to the nearest $100, daily rates to the nearest $1.
    private static decimal RoundPrice(decimal price, string kind) =>
        kind == "sale" ? Math.Round(price / 100) * 100 : Math.Round(price);

    private record Target(int Year, int Mileage, int Seats, BodyType? Body, string? Make, string? Model, FuelType? Fuel, TransmissionType? Gearbox);

    private static Target Normalize(CarFacts f) => new(
        f.Year ?? DateTime.Today.Year,
        Math.Max(0, f.Mileage ?? 0),
        f.Seats is > 0 ? f.Seats.Value : 5,
        Enum.TryParse<BodyType>(f.BodyType, true, out var b) ? b : null,
        string.IsNullOrWhiteSpace(f.Make) ? null : f.Make.Trim(),
        string.IsNullOrWhiteSpace(f.Model) ? null : f.Model.Trim(),
        Enum.TryParse<FuelType>(f.FuelType, true, out var fu) ? fu : null,
        Enum.TryParse<TransmissionType>(f.Transmission, true, out var g) ? g : null);
}
