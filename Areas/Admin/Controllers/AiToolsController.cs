using System.Text.RegularExpressions;
using CarSellingAndRental.Services.AdminAi;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Areas.Admin.Controllers;

/// <summary>AI helpers for the car form (admins only, through AdminControllerBase).</summary>
public class AiToolsController : AdminControllerBase
{
    private readonly ILogger<AiToolsController> logger;
    private readonly IStringLocalizer<SharedResource> l;

    public AiToolsController(ILogger<AiToolsController> logger, IStringLocalizer<SharedResource> l)
    {
        this.logger = logger;
        this.l = l;
    }

    public record DescriptionRequest(CarFacts Facts);
    public record PriceRequest(CarFacts Facts, int? CarId);

    // Writes a listing description from the form fields.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Description([FromBody] DescriptionRequest request, [FromServices] ICarDescriptionWriter writer, CancellationToken ct)
    {
        var facts = request.Facts;
        if (string.IsNullOrWhiteSpace(facts.Make) || string.IsNullOrWhiteSpace(facts.Model))
            return BadRequest(new { error = l["Fill in at least the make and the model first."].Value });

        try
        {
            var result = await writer.WriteAsync(facts with { Make = Trim(facts.Make, 50), Model = Trim(facts.Model, 50), Color = Trim(facts.Color, 30) }, ct);
            return Ok(new { text = result.Text, warnings = result.Warnings.Select(Translate).ToList() });
        }
        catch (AdminAiUnavailableException ex)
        {
            logger.LogWarning(ex, "AI description writer unavailable");
            return StatusCode(503, new { error = Translate(ex.Message) });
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
            catch (FormatException) { return BadRequest(new { error = l["The image couldn't be read."].Value }); }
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
            return BadRequest(new { error = l["Choose a photo first (upload a file - photos from other websites can't be analysed)."].Value });
        if (image.Length > PhotoRules.MaxImageBytes)
            return BadRequest(new { error = l["The photo is too large (maximum 5 MB)."].Value });
        if (PhotoRules.DetectMediaType(image) is not { } mediaType)
            return BadRequest(new { error = l["Only JPG, JFIF, PNG, WEBP or GIF photos are supported."].Value });

        var makes = await db.Cars.Select(c => c.Make).Distinct().OrderBy(m => m).ToListAsync(ct);
        try
        {
            var facts = await analyzer.AnalyzeAsync(image, mediaType, makes, ct);
            return Ok(facts with { Note = facts.Note is null ? null : Translate(facts.Note) });
        }
        catch (AdminAiUnavailableException ex)
        {
            logger.LogWarning(ex, "AI photo analyzer unavailable");
            return StatusCode(503, new { error = Translate(ex.Message) });
        }
    }

    // Messages from the AI services that contain a value (a number, a word, a model name) are matched to a
    // translation key with a {0} placeholder; fixed messages are looked up as they are.
    private static readonly (Regex Pattern, string Key)[] VariableMessages =
    new[] {
        (new Regex(@"^the number (.+) is not in the facts$"), "the number {0} is not in the facts"),
        (new Regex("^\"(.+)\" is not in the facts$"), "\"{0}\" is not in the facts"),
        (new Regex("^the make \"(.+)\" is missing$"), "the make \"{0}\" is missing"),
        (new Regex(@"^The AI model '(.+)' isn't downloaded yet\. Run: ollama pull \1$"), "The AI model '{0}' isn't downloaded yet. Run: ollama pull {0}"),
        (new Regex(@"^The vision model '(.+)' isn't downloaded yet\. Run: ollama pull \1$"), "The vision model '{0}' isn't downloaded yet. Run: ollama pull {0}"),
    };

    private string Translate(string message)
    {
        foreach (var (pattern, key) in VariableMessages)
            if (pattern.Match(message) is { Success: true } m)
                return l[key, m.Groups[1].Value].Value;
        return l[message].Value;
    }

    private static string? Trim(string? s, int max) => s is null ? null : s.Trim() is var t && t.Length > max ? t[..max] : s.Trim();
}
