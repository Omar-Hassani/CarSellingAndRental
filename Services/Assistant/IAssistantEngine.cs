using System.Collections.Concurrent;

namespace CarSellingAndRental.Services.Assistant;

public record AssistantReply(string Text, IReadOnlyCollection<int> CarIds, bool ConversationReset = false);

/// <summary>
/// An AI engine behind the CarHub assistant. Chosen by the "Assistant:Provider" setting:
/// "Ollama" (free local model) or "Anthropic" (Claude, needs an API key).
/// </summary>
public interface IAssistantEngine
{
    /// <summary>Shown in logs and the chat header, e.g. "Qwen 2.5 (local)".</summary>
    string DisplayName { get; }

    /// <summary>False when the engine can't run at all (e.g. Claude without an API key).</summary>
    bool IsConfigured { get; }

    Task<AssistantReply> AskAsync(string conversationId, string userMessage, CancellationToken ct);

    void Reset(string conversationId);
}

/// <summary>Thrown when the AI engine can't be reached, so the chat can show a helpful message.</summary>
public class AssistantUnavailableException : Exception
{
    public AssistantUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>One request at a time per conversation, so turns never interleave.</summary>
internal static class ConversationLocks
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new();

    public static SemaphoreSlim For(string conversationId) => Locks.GetOrAdd(conversationId, _ => new SemaphoreSlim(1, 1));
}
