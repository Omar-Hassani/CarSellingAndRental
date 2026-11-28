using CarSellingAndRental.Services.AdminAi;
using Microsoft.AspNetCore.Mvc;

namespace CarSellingAndRental.Areas.Admin.Controllers;

/// <summary>AI helpers for the car form (admins only, through AdminControllerBase).</summary>
public class AiToolsController(ILogger<AiToolsController> logger) : AdminControllerBase
{
    public record DescriptionRequest(CarFacts Facts);
    public record PriceRequest(CarFacts Facts, int? CarId);

    // Writes a listing description from the form fields.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Description([FromBody] DescriptionRequest request, [FromServices] ICarDescriptionWriter writer, CancellationToken ct)
    {
        var facts = request.Facts;
        if (string.IsNullOrWhiteSpace(facts.Make) || string.IsNullOrWhiteSpace(facts.Model))
            return BadRequest(new { error = "Fill in at least the make and the model first." });

        try
        {
            var result = await writer.WriteAsync(facts with { Make = Trim(facts.Make, 50), Model = Trim(facts.Model, 50), Color = Trim(facts.Color, 30) }, ct);
            return Ok(new { text = result.Text, warnings = result.Warnings });
        }
        catch (AdminAiUnavailableException ex)
        {
            logger.LogWarning(ex, "AI description writer unavailable");
            return StatusCode(503, new { error = ex.Message });
        }
    }

    // Suggests a sale price and a daily rate from the most similar cars (KNN).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Price([FromBody] PriceRequest request, [FromServices] PriceEstimator estimator, CancellationToken ct)
    {
        var (sale, rent) = await estimator.EstimateAsync(request.Facts, request.CarId, ct);
        return Ok(new { sale, rent });
    }

    private static string? Trim(string? s, int max) => s is null ? null : s.Trim() is var t && t.Length > max ? t[..max] : s.Trim();
}
