using System.Text.RegularExpressions;
using Anthropic.Exceptions;
using CarSellingAndRental.Data;
using CarSellingAndRental.Helpers;
using CarSellingAndRental.Services.Assistant;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Controllers;

public record AssistantRequest(string? Message);

public partial class AssistantController : Controller
{
    private const string ConversationCookie = "carhub_assistant";
    private const int MaxMessageLength = 1000;
    private const int MaxMessagesPerHour = 40;

    private readonly IAssistantEngine _assistant;
    private readonly ApplicationDbContext _db;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AssistantController> _logger;
    private readonly IStringLocalizer<SharedResource> _l;

    public AssistantController(IAssistantEngine assistant, ApplicationDbContext db, IMemoryCache cache, ILogger<AssistantController> logger,
        IStringLocalizer<SharedResource> localizer)
    {
        _assistant = assistant;
        _db = db;
        _cache = cache;
        _logger = logger;
        _l = localizer;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Chat([FromBody] AssistantRequest request, CancellationToken ct)
    {
        var message = request.Message?.Trim() ?? string.Empty;
        if (message.Length == 0)
            return BadRequest(new { error = _l["Please type a message."].Value });
        if (message.Length > MaxMessageLength)
            return BadRequest(new { error = _l["Messages are limited to {0} characters.", MaxMessageLength].Value });
        if (!_assistant.IsConfigured)
            return Ok(new { reply = _l["The AI assistant isn't configured on this server yet. An administrator needs to add an Anthropic API key or switch to the local Ollama engine."].Value, cars = Array.Empty<object>() });
        if (IsRateLimited())
            return StatusCode(429, new { error = _l["You've sent a lot of messages. Please wait a while and try again."].Value });

        try
        {
            var result = await _assistant.AskAsync(ConversationId(), message, ct);
            return Ok(new { reply = result.Text, cars = await CarCardsAsync(result), reset = result.ConversationReset });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The browser left (page refreshed, closed or navigated away) before the answer was ready:
            // nobody is waiting for a reply, so end quietly instead of surfacing an unhandled exception.
            return new EmptyResult();
        }
        catch (AssistantUnavailableException ex)
        {
            _logger.LogWarning(ex, "Assistant engine {Engine} unavailable", _assistant.DisplayName);
            return StatusCode(503, new { error = ex.Message });
        }
        catch (AnthropicUnauthorizedException ex)
        {
            _logger.LogError(ex, "Anthropic API key was rejected");
            return StatusCode(503, new { error = _l["The AI assistant is misconfigured (invalid API key)."].Value });
        }
        catch (Exception ex) when (ex is AnthropicRateLimitException or AnthropicOverloadedException or Anthropic5xxException or AnthropicIOException)
        {
            _logger.LogWarning(ex, "Anthropic API temporarily unavailable");
            return StatusCode(503, new { error = _l["The assistant is busy right now. Please try again in a moment."].Value });
        }
        catch (AnthropicException ex)
        {
            _logger.LogError(ex, "Anthropic API request failed");
            return StatusCode(502, new { error = _l["Something went wrong with the assistant. Please try again."].Value });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Reset()
    {
        if (Request.Cookies.TryGetValue(ConversationCookie, out var id))
            _assistant.Reset(id);
        Response.Cookies.Delete(ConversationCookie);
        return Ok(new { ok = true });
    }

    // Cards for the cars the reply links to, in the order they appear.
    private async Task<object[]> CarCardsAsync(AssistantReply result)
    {
        var linked = CarLinkRegex().Matches(result.Text)
            .Select(m => int.Parse(m.Groups[1].Value))
            .Where(result.CarIds.Contains)
            .Distinct()
            .Take(4)
            .ToList();
        if (linked.Count == 0) return [];

        var cars = await _db.Cars.Where(c => linked.Contains(c.Id)).ToListAsync();
        return linked
            .Select(id => cars.FirstOrDefault(c => c.Id == id))
            .Where(c => c is not null)
            .Select(c => (object)new
            {
                id = c!.Id,
                title = c.Title,
                image = c.DisplayImage,
                price = c.IsForSale && c.Price.HasValue ? c.Price.Money() : null,
                rate = c.IsForRent && c.DailyRate.HasValue ? _l["{0}/day", c.DailyRate.Money()].Value : null,
                url = Url.Action("Details", "Cars", new { id = c.Id }),
            })
            .ToArray();
    }

    private string ConversationId()
    {
        if (Request.Cookies.TryGetValue(ConversationCookie, out var id) && Guid.TryParse(id, out _))
            return id;

        id = Guid.NewGuid().ToString("N");
        Response.Cookies.Append(ConversationCookie, id, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
        });
        return id;
    }

    private bool IsRateLimited()
    {
        var key = $"assistant-rate:{HttpContext.Connection.RemoteIpAddress}";
        var count = _cache.GetOrCreate(key, e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            return new int[1];
        })!;
        return Interlocked.Increment(ref count[0]) > MaxMessagesPerHour;
    }

    [GeneratedRegex(@"/Cars/Details/(\d+)")]
    private static partial Regex CarLinkRegex();
}
