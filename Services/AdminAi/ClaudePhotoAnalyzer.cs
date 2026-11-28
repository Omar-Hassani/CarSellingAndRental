using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;

namespace CarSellingAndRental.Services.AdminAi;

/// <summary>Recognises cars in photos with Claude (image input + structured output).</summary>
public class ClaudePhotoAnalyzer(IConfiguration config, ILogger<ClaudePhotoAnalyzer> logger, AnthropicClient? client = null) : IPhotoAnalyzer
{
    public async Task<PhotoFacts> AnalyzeAsync(byte[] image, string mediaType, IReadOnlyList<string> knownMakes, CancellationToken ct)
    {
        if (client is null)
            throw new AdminAiUnavailableException("No Anthropic API key is configured.");

        var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(PhotoRules.Schema(knownMakes).ToJsonString())!;
        MediaType type = mediaType switch
        {
            "image/png" => MediaType.ImagePng,
            "image/webp" => MediaType.ImageWebP,
            "image/gif" => MediaType.ImageGif,
            _ => MediaType.ImageJpeg,
        };

        Message message;
        try
        {
            message = await client.Messages.Create(new MessageCreateParams
            {
                Model = config["Anthropic:Model"] ?? "claude-opus-5-5",
                MaxTokens = 2000,
                Messages =
                [
                    new UserMessageParam
                    {
                        Content = new List<ContentBlockParam>
                        {
                            new ImageBlockParam { Source = new Base64ImageSource { Data = Convert.ToBase64String(image), MediaType = type } },
                            new TextBlockParam { Text = PhotoRules.Prompt },
                        },
                    },
                ],
                OutputConfig = new OutputConfig { Effort = Effort.Low, Format = new JsonOutputFormat { Schema = schema } },
            }, ct);
        }
        catch (AnthropicException ex)
        {
            throw new AdminAiUnavailableException("The Claude API request failed. Please try again.", ex);
        }

        var json = string.Concat(message.Content.Select(b => b.TryPickText(out TextBlock? t) ? t.Text : ""));
        logger.LogInformation("Photo analysis -> {Json}", json);
        return PhotoRules.ToFacts(json, knownMakes);
    }
}
