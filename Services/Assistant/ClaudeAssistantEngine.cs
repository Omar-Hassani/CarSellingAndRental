using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Services.Assistant;

/// <summary>
/// Claude engine for the CarHub assistant (needs an Anthropic API key): sends the conversation to Claude, runs the tools Claude asks for
/// against the database, and loops until Claude has a final answer for the customer.
/// </summary>
public class ClaudeAssistantEngine : IAssistantEngine
{
    // Conversations are kept on the server exactly as sent. The history is append-only
    // (earlier turns are never edited), which the model requires for its reasoning blocks.
    private const int MaxMessagesPerConversation = 60;
    private const int MaxToolRoundsPerTurn = 6;
    private static readonly TimeSpan ConversationLifetime = TimeSpan.FromMinutes(45);

    private readonly AnthropicClient? _client;
    private readonly IMemoryCache _cache;
    private readonly CarAssistantTools _tools;
    private readonly IConfiguration _config;
    private readonly ILogger<ClaudeAssistantEngine> _logger;
    private readonly IStringLocalizer<SharedResource> _l;

    public ClaudeAssistantEngine(IMemoryCache cache, CarAssistantTools tools, IConfiguration config,
        ILogger<ClaudeAssistantEngine> logger, IStringLocalizer<SharedResource> localizer, AnthropicClient? client = null)
    {
        _l = localizer;
        _client = client;
        _cache = cache;
        _tools = tools;
        _config = config;
        _logger = logger;
    }

    public string DisplayName => "Claude";

    public bool IsConfigured => _client is not null;

    public void Reset(string conversationId) => _cache.Remove(CacheKey(conversationId));

    public async Task<AssistantReply> AskAsync(string conversationId, string userMessage, CancellationToken ct)
    {
        if (_client is null)
            return new AssistantReply(_l["The AI assistant is not configured yet. Add an Anthropic API key to enable it."].Value, []);

        var gate = ConversationLocks.For(conversationId);
        await gate.WaitAsync(ct);
        try
        {
            var reset = false;
            var conversation = _cache.Get<Conversation>(CacheKey(conversationId));
            if (conversation is null || conversation.Messages.Count >= MaxMessagesPerConversation)
            {
                reset = conversation is not null;
                conversation = new Conversation(AssistantPrompt.Build());
            }

            var turnStart = conversation.Messages.Count;
            conversation.Messages.Add(new BetaUserMessageParam { Content = userMessage });

            try
            {
                var text = await RunTurnAsync(conversation, ct);
                _cache.Set(CacheKey(conversationId), conversation, new MemoryCacheEntryOptions { SlidingExpiration = ConversationLifetime });
                return new AssistantReply(text, _tools.MentionedCarIds, reset);
            }
            catch (Exception ex)
            {
                // Roll back this turn. Removing only the trailing messages keeps the history valid.
                conversation.Messages.RemoveRange(turnStart, conversation.Messages.Count - turnStart);
                if (ex is RefusalException)
                    return new AssistantReply(_l["Sorry, I can't help with that request. I can help you find, compare, buy or rent a car on CarHub."].Value, []);
                throw;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<string> RunTurnAsync(Conversation conversation, CancellationToken ct)
    {
        for (var round = 0; round < MaxToolRoundsPerTurn; round++)
        {
            var response = await _client!.Beta.Messages.Create(new MessageCreateParams
            {
                Model = _config["Anthropic:Model"] ?? "claude-opus-5-5",
                MaxTokens = 16000,
                System = conversation.SystemPrompt,
                Tools = conversation.Tools,
                Messages = conversation.Messages,
                OutputConfig = new BetaOutputConfig { Effort = ParseEffort(_config["Anthropic:Effort"]) },
                // Cache the frozen system prompt, tools and history between rounds and turns.
                CacheControl = new BetaCacheControlEphemeral(),
                // If a safety classifier declines a request, another model answers instead of the chat failing.
                Betas = [AnthropicBeta.ServerSideFallback2026_07_01],
                Fallbacks = new Default(),
            }, ct);

            if (response.StopReason == "refusal")
                throw new RefusalException();

            conversation.Messages.Add(new BetaAssistantMessageParam { Content = EchoContent(response.Content) });

            var toolCalls = response.Content
                .Select(b => b.TryPickToolUse(out BetaToolUseBlock? use) ? use : null)
                .OfType<BetaToolUseBlock>()
                .ToList();

            if (response.StopReason != "tool_use" || toolCalls.Count == 0)
            {
                var text = string.Join("\n\n", response.Content
                    .Select(b => b.TryPickText(out BetaTextBlock? t) ? t.Text : null)
                    .OfType<string>()).Trim();
                if (response.StopReason == "max_tokens") text += "\n\n" + _l["(My answer was cut short. Ask me to continue.)"].Value;
                return text.Length > 0 ? text : _l["Sorry, I couldn't come up with an answer. Could you rephrase your question?"].Value;
            }

            // One result per tool call, all returned together in the next user message.
            List<BetaContentBlockParam> results = [];
            foreach (var call in toolCalls)
            {
                var (result, isError) = await _tools.ExecuteAsync(call.Name, call.Input);
                _logger.LogInformation("Assistant tool {Tool} -> {Status}", call.Name, isError ? "error" : "ok");
                results.Add(new BetaToolResultBlockParam { ToolUseID = call.ID, Content = result, IsError = isError });
            }
            conversation.Messages.Add(new BetaUserMessageParam { Content = results });
        }

        return "Sorry, that took too many steps. Could you ask in a simpler way?";
    }

    /// <summary>
    /// Converts Claude's response blocks into the assistant message we send back next time.
    /// Thinking blocks are echoed unchanged (with their signatures). If a fallback model took over,
    /// the fallback block stays in place and only text is kept from before it.
    /// </summary>
    private static List<BetaContentBlockParam> EchoContent(IReadOnlyList<BetaContentBlock> content)
    {
        var lastFallback = -1;
        for (var i = 0; i < content.Count; i++)
            if (content[i].TryPickFallback(out _)) lastFallback = i;

        List<BetaContentBlockParam> echo = [];
        for (var i = 0; i < content.Count; i++)
        {
            var block = content[i];
            var beforeFallback = i < lastFallback;

            if (block.TryPickText(out BetaTextBlock? text))
                echo.Add(new BetaTextBlockParam { Text = text.Text });
            else if (block.TryPickFallback(out BetaFallbackBlock? fallback))
                echo.Add(new BetaFallbackBlockParam { From = new() { Model = fallback.From.Model }, To = new() { Model = fallback.To.Model } });
            else if (beforeFallback)
                continue;
            else if (block.TryPickThinking(out BetaThinkingBlock? thinking))
                echo.Add(new BetaThinkingBlockParam { Thinking = thinking.Thinking, Signature = thinking.Signature });
            else if (block.TryPickRedactedThinking(out BetaRedactedThinkingBlock? redacted))
                echo.Add(new BetaRedactedThinkingBlockParam { Data = redacted.Data });
            else if (block.TryPickToolUse(out BetaToolUseBlock? use))
                echo.Add(new BetaToolUseBlockParam { ID = use.ID, Name = use.Name, Input = use.Input });
        }
        return echo;
    }

    private static Effort ParseEffort(string? value) => value?.ToLowerInvariant() switch
    {
        "medium" => Effort.Medium,
        "high" => Effort.High,
        _ => Effort.Low,
    };

    private static string CacheKey(string conversationId) => $"assistant:claude:{conversationId}";

    private sealed class RefusalException : Exception;

    private sealed class Conversation(string systemPrompt)
    {
        public string SystemPrompt { get; } = systemPrompt;
        public List<BetaToolUnion> Tools { get; } = CarAssistantTools.ForClaude();
        public List<BetaMessageParam> Messages { get; } = [];
    }
}
