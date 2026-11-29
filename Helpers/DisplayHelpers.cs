using System.ComponentModel.DataAnnotations;
using System.Reflection;
using CarSellingAndRental.Models;

namespace CarSellingAndRental.Helpers;

public static class DisplayHelpers
{
    public static string DisplayName(this Enum value) =>
        value.GetType().GetMember(value.ToString()).FirstOrDefault()?
            .GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString();

    public static string BadgeClass(this RentalStatus status) => status switch
    {
        RentalStatus.Pending => "badge-soft-warning",
        RentalStatus.Confirmed => "badge-soft-success",
        RentalStatus.Completed => "badge-soft-info",
        _ => "badge-soft-danger"
    };

    public static string BadgeClass(this PurchaseStatus status) => status switch
    {
        PurchaseStatus.Pending => "badge-soft-warning",
        PurchaseStatus.Accepted => "badge-soft-success",
        PurchaseStatus.Completed => "badge-soft-info",
        _ => "badge-soft-danger"
    };

    public static string FuelIcon(this FuelType fuel) => fuel switch
    {
        FuelType.Electric => "bi-lightning-charge",
        FuelType.Hybrid => "bi-recycle",
        _ => "bi-fuel-pump"
    };

    // In Arabic the price is wrapped in invisible left-to-right isolation marks, so "$41,500" is not shown as "41,500$".
    public static string Money(this decimal value) =>
        Languages.IsArabic ? "\u2066" + value.ToString("$#,0") + "\u2069" : value.ToString("$#,0");

    public static string Money(this decimal? value) => value.HasValue ? value.Value.Money() : "—";
}
