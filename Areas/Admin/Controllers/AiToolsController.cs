using CarSellingAndRental.Services.AdminAi;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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

    public record PhotoRequest(string? ImageBase64, string? ImageUrl);

    // Recognises the car in a photo and returns the details to pre-fill the form.
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<IActionResult> Photo([FromBody] PhotoRequest request, [FromServices] IPhotoAnalyzer analyzer,
        [FromServices] IWebHostEnvironment env, [FromServices] CarSellingAndRental.Data.ApplicationDbContext db, CancellationToken ct)
    {
        byte[]? image = null;
        if (!string.IsNullOrWhiteSpace(request.ImageBase64))
        {
            var data = request.ImageBase64;
            var comma = data.IndexOf(','); // "data:image/jpeg;base64,...."
            if (data.StartsWith("data:") && comma > 0) data = data[(comma + 1)..];
            try { image = Convert.FromBase64String(data); }
            catch (FormatException) { return BadRequest(new { error = "The image couldn't be read." }); }
        }
        else if (request.ImageUrl is { } url && (url.StartsWith("/images/") || url.StartsWith("/uploads/")))
        {
            // Only the site's own images are read from disk (no downloading from other servers).
            var root = Path.GetFullPath(env.WebRootPath);
            var path = Path.GetFullPath(Path.Combine(root, url.TrimStart('/').Split('?')[0].Replace('/', Path.DirectorySeparatorChar)));
            if (path.StartsWith(root + Path.DirectorySeparatorChar) && System.IO.File.Exists(path))
                image = await System.IO.File.ReadAllBytesAsync(path, ct);
        }

        if (image is null)
            return BadRequest(new { error = "Choose a photo first (upload a file - photos from other websites can't be analysed)." });
        if (image.Length > PhotoRules.MaxImageBytes)
            return BadRequest(new { error = "The photo is too large (maximum 5 MB)." });
        if (PhotoRules.DetectMediaType(image) is not { } mediaType)
            return BadRequest(new { error = "Only JPG, PNG, WEBP or GIF photos are supported." });

        var makes = await db.Cars.Select(c => c.Make).Distinct().OrderBy(m => m).ToListAsync(ct);
        try
        {
            return Ok(await analyzer.AnalyzeAsync(image, mediaType, makes, ct));
        }
        catch (AdminAiUnavailableException ex)
        {
            logger.LogWarning(ex, "AI photo analyzer unavailable");
            return StatusCode(503, new { error = ex.Message });
        }
    }

    private static string? Trim(string? s, int max) => s is null ? null : s.Trim() is var t && t.Length > max ? t[..max] : s.Trim();
}
