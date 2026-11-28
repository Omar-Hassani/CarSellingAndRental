using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;

namespace CarSellingAndRental.Services.AdminAi;

/// <summary>Writes descriptions with Claude, rewriting them if the fact check fails.</summary>
public class ClaudeDescriptionWriter(IConfiguration config, ILogger<ClaudeDescriptionWriter> logger, AnthropicClient? client = null) : ICarDescriptionWriter
{
    public async Task<DescriptionResult> WriteAsync(CarFacts facts, CancellationToken ct)
    {
        if (client is null)
            throw new AdminAiUnavailableException("No Anthropic API key is configured.");

        var messages = new List<MessageParam> { new UserMessageParam { Content = DescriptionRules.Prompt(facts) } };
        var text = "";
        var problems = new List<string>();

        for (var attempt = 1; attempt <= DescriptionRules.MaxAttempts; attempt++)
        {
            Message response;
            try
            {
                response = await client.Messages.Create(new MessageCreateParams
                {
                    Model = config["Anthropic:Model"] ?? "claude-opus-5-5",
                    MaxTokens = 4000,
                    Messages = messages,
                    OutputConfig = new OutputConfig { Effort = Effort.Low },
                }, ct);
            }
            catch (AnthropicException ex)
            {
                throw new AdminAiUnavailableException("The Claude API request failed. Please try again.", ex);
            }

            text = DescriptionRules.Clean(string.Concat(response.Content.Select(b => b.TryPickText(out TextBlock? t) ? t.Text : "")));
            problems = DescriptionRules.Check(text, facts);
            logger.LogInformation("Description attempt {Attempt}: {Problems}", attempt, problems.Count == 0 ? "ok" : string.Join("; ", problems));
            if (problems.Count == 0) break;

            messages.Add(new AssistantMessageParam { Content = text });
            messages.Add(new UserMessageParam { Content = DescriptionRules.FixRequest(problems) });
        }

        return new DescriptionResult(text, problems);
    }
}
