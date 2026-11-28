using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using CarSellingAndRental.Models;

namespace CarSellingAndRental.Services.SmartSearch;

/// <summary>Smart search with Claude, using structured outputs (the reply is guaranteed to match the JSON schema).</summary>
public class ClaudeSmartSearchParser(IConfiguration config, ILogger<ClaudeSmartSearchParser> logger, AnthropicClient? client = null) : ISmartSearchParser
{
    public async Task<CarFilterViewModel> ParseAsync(string text, SmartSearchContext context, CancellationToken ct)
    {
        if (client is null)
            throw new SmartSearchUnavailableException("No Anthropic API key is configured.");

        var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(SmartSearchForm.Schema().ToJsonString())!;
        Message message;
        try
        {
            message = await client.Messages.Create(new MessageCreateParams
            {
                Model = config["Anthropic:Model"] ?? "claude-opus-5-5",
                MaxTokens = 2000,
                System = SmartSearchForm.InstructionsFor(context),
                Messages = [new UserMessageParam { Content = text }],
                OutputConfig = new OutputConfig { Effort = Effort.Low, Format = new JsonOutputFormat { Schema = schema } },
            }, ct);
        }
        catch (AnthropicException ex)
        {
            throw new SmartSearchUnavailableException("The Claude API request failed.", ex);
        }

        var json = string.Concat(message.Content.Select(b => b.TryPickText(out TextBlock? t) ? t.Text : ""));
        logger.LogInformation("Smart search \"{Text}\" -> {Json}", text, json.ReplaceLineEndings(" "));
        return SmartSearchForm.ToFilter(json, text, context);
    }
}
