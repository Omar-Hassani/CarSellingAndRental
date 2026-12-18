using CarSellingAndRental.Helpers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using CarSellingAndRental.Services.SmartSearch;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Services.Assistant;

/// <summary>
/// Free, local engine for the CarHub assistant: runs an open model (default Qwen 2.5 3B) through Ollama
/// on the same machine - no API key or internet connection needed. Uses the same tools and instructions as Claude.
/// </summary>
public partial class OllamaAssistantEngine : IAssistantEngine
{
    private const int MaxMessagesPerConversation = 50;
    private const int MaxToolRoundsPerTurn = 6;
    private static readonly TimeSpan ConversationLifetime = TimeSpan.FromMinutes(45);

    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly CarAssistantTools _tools;
    private readonly ILogger<OllamaAssistantEngine> _logger;
    private readonly string _model;
    private readonly IConfiguration _config;
    private readonly IStringLocalizer<SharedResource> _l;

    public OllamaAssistantEngine(HttpClient http, IMemoryCache cache, CarAssistantTools tools, IConfiguration config, ILogger<OllamaAssistantEngine> logger,
        IStringLocalizer<SharedResource> localizer)
    {
        _l = localizer;
        _http = http;
        _cache = cache;
        _tools = tools;
        _logger = logger;
        _config = config;
        _model = config["Ollama:Model"] ?? "qwen2.5:3b";
    }

    public string DisplayName => $"{_model} (local)";

    public bool IsConfigured => true;

    public void Reset(string conversationId) => _cache.Remove(CacheKey(conversationId));

    public async Task<AssistantReply> AskAsync(string conversationId, string userMessage, CancellationToken ct)
    {
        var gate = ConversationLocks.For(conversationId);
        await gate.WaitAsync(ct);
        try
        {
            var reset = false;
            var messages = _cache.Get<List<JsonObject>>(CacheKey(conversationId));
            if (messages is null || messages.Count >= MaxMessagesPerConversation)
            {
                reset = messages is not null;
                messages = new List<JsonObject> { Message("system", AssistantPrompt.Build()) };
            }

            var turnStart = messages.Count;
            var previousReply = messages.LastOrDefault(m => m["role"]?.GetValue<string>() == "assistant")?["content"]?.GetValue<string>();
            messages.Add(Message("user", userMessage));
            try
            {
                // Small models tend to answer anything, so a quick classification call keeps the assistant on topic.
                // Clear car questions and follow-ups about cars just shown skip it: no extra call, no misjudgement.
                var obviouslyOnTopic = SmartSearchRules.IsClearlyAboutCars(userMessage) || IsFollowUpAboutShownCars(previousReply, userMessage);
                var text = obviouslyOnTopic || await IsOnTopicAsync(previousReply, userMessage, ct)
                    ? await RunTurnAsync(messages, null, ct)
                    : OffTopicReply(userMessage);
                if (messages[^1]["role"]?.GetValue<string>() == "user")
                    messages.Add(Message("assistant", text));
                _cache.Set(CacheKey(conversationId), messages, new MemoryCacheEntryOptions { SlidingExpiration = ConversationLifetime });
                return new AssistantReply(text, _tools.MentionedCarIds, reset);
            }
            catch
            {
                messages.RemoveRange(turnStart, messages.Count - turnStart);
                throw;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    // "note" is extra guidance attached to the request copy of the customer's message (never stored in the history).
    private async Task<string> RunTurnAsync(List<JsonObject> messages, string? note, CancellationToken ct)
    {
        var corrected = false;
        for (var round = 0; round < MaxToolRoundsPerTurn; round++)
        {
            var reply = await ChatAsync(messages, note, ct);
            messages.Add(reply);

            var toolCalls = reply["tool_calls"] as JsonArray;
            if (toolCalls is null || toolCalls.Count == 0)
            {
                var text = reply["content"]?.GetValue<string>()?.Trim() ?? string.Empty;
                var invented = InventedCarIds(messages, text);
                // A color search that found nothing, and no other car shown: use the app's own sentence, so the brand
                // and color are exactly the ones searched for (the small model sometimes swaps the brand name).
                if (_tools.NoMatchReply is { } noMatch && _tools.MentionedCarIds.Count == 0)
                {
                    reply["content"] = noMatch; // the history keeps the corrected sentence too
                    return noMatch;
                }
                if (invented.Count == 0)
                    return text.Length > 0 ? text : "Sorry, I couldn't come up with an answer. Could you rephrase your question?";

                // The model linked to cars no tool returned (made-up ids): never show them. Drop the reply and ask once more.
                _logger.LogWarning("Assistant linked to unknown car ids {Ids}", string.Join(", ", invented));
                messages.RemoveAt(messages.Count - 1);
                if (corrected) return NoCarsFoundReply(messages);
                corrected = true;
                note = $"{note} (Use search_cars to find real cars and link only to cars from the tool results.)".Trim();
                continue;
            }

            foreach (var call in toolCalls)
            {
                var name = call?["function"]?["name"]?.GetValue<string>() ?? string.Empty;
                var (result, isError) = await _tools.ExecuteAsync(name, ParseArguments(call?["function"]?["arguments"]));
                _logger.LogInformation("Assistant tool {Tool}({Args}) -> {Status}", name, call?["function"]?["arguments"]?.ToJsonString(), isError ? "error" : "ok");
                var toolMessage = Message("tool", isError ? $"Error: {result}" : result);
                toolMessage["tool_name"] = name;
                messages.Add(toolMessage);
            }
        }

        return "Sorry, that took too many steps. Could you ask in a simpler way?";
    }

    private const string TopicCheckPrompt = """
        You are a filter for the chat assistant of CarHub, a website that sells and rents cars.
        Put the customer's latest message (any language) into one category:
        - "cars": anything about cars, car models or brands, buying, renting, prices, budgets, availability, dates, bookings,
          CarHub's opening hours, location, contact, policies, insurance or payment.
        - "chat": greetings, thanks, yes/no, short follow-ups to the previous reply, questions about the assistant.
        - "unrelated": a request for something that has nothing to do with cars or CarHub (poems, stories, jokes, homework,
          programming, football, news, politics, recipes, general knowledge).

        Examples:
        "Is the Tesla Model 3 available next week?" -> cars
        "what are your opening hours?" -> cars
        "مرحبا" -> chat
        "the second one please" -> chat
        "Write me a poem about football" -> unrelated
        "ما هي عاصمة فرنسا؟" -> unrelated
        """;

    private async Task<bool> IsOnTopicAsync(string? previousReply, string userMessage, CancellationToken ct)
    {
        var context = previousReply is null ? "" : $"Assistant's previous reply: {Truncate(previousReply, 400)}\n";
        var request = new JsonObject
        {
            ["model"] = _model,
            ["stream"] = false,
            ["keep_alive"] = "30m",
            ["messages"] = new JsonArray(
                Message("system", TopicCheckPrompt),
                Message("user", $"{context}Customer's latest message: {userMessage}")),
            // Structured output: Ollama forces the reply to match this JSON schema.
            ["format"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["category"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("cars", "chat", "unrelated") },
                },
                ["required"] = new JsonArray("category"),
            },
            ["options"] = OllamaSettings.Options(_config, 0),
        };

        var message = await SendAsync(request, ct);
        try
        {
            var category = JsonNode.Parse(message["content"]?.GetValue<string>() ?? "{}")?["category"]?.GetValue<string>();
            _logger.LogInformation("Assistant topic check: {Category}", category);
            return category != "unrelated"; // Only clearly unrelated requests are blocked.
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return true; // Never block a customer because the filter misbehaved.
        }
    }

    private static bool IsArabic(string text) => text.Any(c => c is >= '؀' and <= 'ۿ');

    private static readonly string[] ReferenceWords =
        new[] { "first", "second", "third", "last", "it", "its", "this", "that", "these", "those", "one", "more", "them",
         "الاول", "الاولي", "الثاني", "الثانيه", "الثالث", "الثالثه", "الاخير", "الاخيره", "هذه", "هذا", "عنها", "عنه", "المزيد", "تفاصيل" };

    // "tell me more about the first one" right after a list of cars refers to those cars.
    private static bool IsFollowUpAboutShownCars(string? previousReply, string userMessage) =>
        previousReply is not null && CarLinkRegex().IsMatch(previousReply) &&
        SmartSearchRules.HasAnyWord(userMessage, ReferenceWords) && !SmartSearchRules.IsCreativeTask(userMessage);

    // Car ids linked in the reply ("/Cars/Details/12") that no tool result in this conversation contains.
    private static List<int> InventedCarIds(List<JsonObject> messages, string reply)
    {
        var linked = CarLinkRegex().Matches(reply).Select(m => int.Parse(m.Groups[1].Value)).ToHashSet();
        if (linked.Count == 0) return new();
        var known = messages.Where(m => m["role"]?.GetValue<string>() == "tool")
            .SelectMany(m => ToolIdRegex().Matches(m["content"]?.GetValue<string>() ?? "").Select(x => int.Parse(x.Groups[1].Value)))
            .ToHashSet();
        return linked.Where(id => !known.Contains(id)).ToList();
    }

    private static string NoCarsFoundReply(List<JsonObject> messages) =>
        IsArabic(messages.LastOrDefault(m => m["role"]?.GetValue<string>() == "user")?["content"]?.GetValue<string>() ?? "")
            ? "عذرًا، لم أجد سيارات مطابقة الآن. جرّب البحث الذكي في صفحة السيارات أو صِف ما تريد بطريقة أخرى."
            : "Sorry, I couldn't find matching cars right now. Try the smart search on the Cars page, or describe what you need in another way.";

    [System.Text.RegularExpressions.GeneratedRegex(@"/Cars/Details/(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex CarLinkRegex();

    [System.Text.RegularExpressions.GeneratedRegex(@"""(?:car_)?id""\s*:\s*(\d+)")]
    private static partial System.Text.RegularExpressions.Regex ToolIdRegex();

    private static string OffTopicReply(string userMessage) => IsArabic(userMessage)
        ? "عذرًا، يمكنني المساعدة فقط في شراء أو استئجار السيارات على CarHub. ما نوع السيارة التي تبحث عنها؟"
        : "Sorry, I can only help with buying or renting cars on CarHub. What kind of car are you looking for?";

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max] + "...";

    // An optional note is appended to the request copy of the customer's latest message; the stored history stays unchanged.
    private Task<JsonObject> ChatAsync(List<JsonObject> messages, string? note, CancellationToken ct)
    {
        var copy = messages.Select(m => (JsonObject)m.DeepClone()).ToList();
        if (note is not null && copy.FindLastIndex(m => m["role"]?.GetValue<string>() == "user") is var i and >= 0)
            copy[i]["content"] = $"{copy[i]["content"]?.GetValue<string>()}\n\n{note}";
        return SendAsync(BuildChatRequest(copy), ct);
    }

    private JsonObject BuildChatRequest(List<JsonObject> messages) => new()
    {
        ["model"] = _model,
        ["stream"] = false,
        ["keep_alive"] = "30m",
        ["messages"] = new JsonArray(messages.Select(m => (JsonNode)m).ToArray()),
        ["tools"] = CarAssistantTools.ForOllama(),
        // Low temperature keeps answers factual; a larger context fits the tools, results and history.
        ["options"] = OllamaSettings.Options(_config, 0.2),
    };

    private async Task<JsonObject> SendAsync(JsonObject request, CancellationToken ct)
    {

        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsJsonAsync("api/chat", request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new AssistantUnavailableException(_l["The local AI engine (Ollama) isn't running. Start Ollama and try again."].Value, ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new AssistantUnavailableException(_l["The local AI model took too long to answer. Please try again."].Value, ex);
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Ollama returned {Status}: {Body}", (int)response.StatusCode, body);
            var notFound = body.Contains("not found", StringComparison.OrdinalIgnoreCase);
            throw new AssistantUnavailableException(notFound
                ? _l["The AI model '{0}' isn't downloaded yet. Run: ollama pull {0}", _model].Value
                : _l["The local AI engine returned an error. Please try again."].Value);
        }

        var message = JsonNode.Parse(body)?["message"] as JsonObject
                      ?? throw new AssistantUnavailableException(_l["The local AI engine returned an empty answer."].Value);
        return (JsonObject)message.DeepClone();
    }

    // Models send tool arguments either as a JSON object or as a JSON string.
    private static IReadOnlyDictionary<string, JsonElement> ParseArguments(JsonNode? arguments)
    {
        try
        {
            var json = arguments switch
            {
                null => "{}",
                JsonValue v when v.TryGetValue(out string? s) => string.IsNullOrWhiteSpace(s) ? "{}" : s,
                _ => arguments.ToJsonString(),
            };
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? new();
        }
        catch (JsonException)
        {
            return new Dictionary<string, JsonElement>();
        }
    }

    private static JsonObject Message(string role, string content) => new() { ["role"] = role, ["content"] = content };

    private static string CacheKey(string conversationId) => $"assistant:ollama:{conversationId}";
}
