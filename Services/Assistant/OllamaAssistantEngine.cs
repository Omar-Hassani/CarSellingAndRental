using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Caching.Memory;

namespace CarSellingAndRental.Services.Assistant;

/// <summary>
/// Free, local engine for the CarHub assistant: runs an open model (default Qwen 2.5 3B) through Ollama
/// on the same machine - no API key or internet connection needed. Uses the same tools and instructions as Claude.
/// </summary>
public class OllamaAssistantEngine : IAssistantEngine
{
    private const int MaxMessagesPerConversation = 50;
    private const int MaxToolRoundsPerTurn = 6;
    private static readonly TimeSpan ConversationLifetime = TimeSpan.FromMinutes(45);

    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly CarAssistantTools _tools;
    private readonly ILogger<OllamaAssistantEngine> _logger;
    private readonly string _model;

    public OllamaAssistantEngine(HttpClient http, IMemoryCache cache, CarAssistantTools tools, IConfiguration config, ILogger<OllamaAssistantEngine> logger)
    {
        _http = http;
        _cache = cache;
        _tools = tools;
        _logger = logger;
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
                messages = [Message("system", AssistantPrompt.Build())];
            }

            var turnStart = messages.Count;
            var previousReply = messages.LastOrDefault(m => m["role"]?.GetValue<string>() == "assistant")?["content"]?.GetValue<string>();
            messages.Add(Message("user", userMessage));
            try
            {
                // Small models tend to answer anything, so a quick classification call keeps the assistant on topic.
                var text = await IsOnTopicAsync(previousReply, userMessage, ct)
                    ? await RunTurnAsync(messages, ct)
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

    private async Task<string> RunTurnAsync(List<JsonObject> messages, CancellationToken ct)
    {
        for (var round = 0; round < MaxToolRoundsPerTurn; round++)
        {
            var reply = await ChatAsync(messages, ct);
            messages.Add(reply);

            var toolCalls = reply["tool_calls"] as JsonArray;
            if (toolCalls is null || toolCalls.Count == 0)
            {
                var text = reply["content"]?.GetValue<string>()?.Trim() ?? string.Empty;
                return text.Length > 0 ? text : "Sorry, I couldn't come up with an answer. Could you rephrase your question?";
            }

            foreach (var call in toolCalls)
            {
                var name = call?["function"]?["name"]?.GetValue<string>() ?? string.Empty;
                var (result, isError) = await _tools.ExecuteAsync(name, ParseArguments(call?["function"]?["arguments"]));
                _logger.LogInformation("Assistant tool {Tool} -> {Status}", name, isError ? "error" : "ok");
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
            ["options"] = new JsonObject { ["temperature"] = 0, ["num_ctx"] = 8192 },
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

    private static string OffTopicReply(string userMessage) => userMessage.Any(c => c is >= '؀' and <= 'ۿ')
        ? "عذرًا، يمكنني المساعدة فقط في شراء أو استئجار السيارات على CarHub. ما نوع السيارة التي تبحث عنها؟"
        : "Sorry, I can only help with buying or renting cars on CarHub. What kind of car are you looking for?";

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max] + "...";

    private Task<JsonObject> ChatAsync(List<JsonObject> messages, CancellationToken ct) => SendAsync(new JsonObject
    {
        ["model"] = _model,
        ["stream"] = false,
        ["keep_alive"] = "30m",
        ["messages"] = new JsonArray(messages.Select(m => (JsonNode)m.DeepClone()).ToArray()),
        ["tools"] = CarAssistantTools.ForOllama(),
        // Low temperature keeps answers factual; a larger context fits the tools, results and history.
        ["options"] = new JsonObject { ["temperature"] = 0.2, ["num_ctx"] = 8192 },
    }, ct);

    private async Task<JsonObject> SendAsync(JsonObject request, CancellationToken ct)
    {

        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsJsonAsync("api/chat", request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new AssistantUnavailableException("The local AI engine (Ollama) isn't running. Start Ollama and try again.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new AssistantUnavailableException("The local AI model took too long to answer. Please try again.", ex);
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Ollama returned {Status}: {Body}", (int)response.StatusCode, body);
            var notFound = body.Contains("not found", StringComparison.OrdinalIgnoreCase);
            throw new AssistantUnavailableException(notFound
                ? $"The AI model '{_model}' isn't downloaded yet. Run: ollama pull {_model}"
                : "The local AI engine returned an error. Please try again.");
        }

        var message = JsonNode.Parse(body)?["message"] as JsonObject
                      ?? throw new AssistantUnavailableException("The local AI engine returned an empty answer.");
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
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? [];
        }
        catch (JsonException)
        {
            return new Dictionary<string, JsonElement>();
        }
    }

    private static JsonObject Message(string role, string content) => new() { ["role"] = role, ["content"] = content };

    private static string CacheKey(string conversationId) => $"assistant:ollama:{conversationId}";
}
