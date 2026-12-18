using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace CarSellingAndRental.Services.AdminAi;

/// <summary>Recognises cars in photos with a free local vision model through Ollama (default Qwen 2.5 VL 3B).</summary>
public class OllamaPhotoAnalyzer : IPhotoAnalyzer
{
    private readonly HttpClient http;
    private readonly IConfiguration config;
    private readonly ILogger<OllamaPhotoAnalyzer> logger;

    public OllamaPhotoAnalyzer(HttpClient http, IConfiguration config, ILogger<OllamaPhotoAnalyzer> logger)
    {
        this.http = http;
        this.config = config;
        this.logger = logger;
        _model = config["Ollama:VisionModel"] ?? "qwen2.5vl:3b";
    }

    private readonly string _model;

    public async Task<PhotoFacts> AnalyzeAsync(byte[] image, string mediaType, IReadOnlyList<string> knownMakes, CancellationToken ct)
    {
        var request = new JsonObject
        {
            ["model"] = _model,
            ["stream"] = false,
            ["keep_alive"] = "10m",
            ["messages"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = PhotoRules.Prompt,
                ["images"] = new JsonArray(Convert.ToBase64String(image)),
            }),
            ["format"] = PhotoRules.Schema(knownMakes),
            ["options"] = OllamaSettings.Options(config, 0, numCtx: null),
        };

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync("api/chat", request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new AdminAiUnavailableException("The local AI engine (Ollama) isn't running. Start Ollama and try again.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new AdminAiUnavailableException("The vision model took too long to answer. Please try again.", ex);
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Ollama vision returned {Status}: {Body}", (int)response.StatusCode, body);
            throw new AdminAiUnavailableException(body.Contains("not found", StringComparison.OrdinalIgnoreCase)
                ? $"The vision model '{_model}' isn't downloaded yet. Run: ollama pull {_model}"
                : "The local AI engine returned an error. Please try again.");
        }

        var json = JsonNode.Parse(body)?["message"]?["content"]?.GetValue<string>() ?? "{}";
        logger.LogInformation("Photo analysis -> {Json}", json.ReplaceLineEndings(" "));
        return PhotoRules.ToFacts(json, knownMakes);
    }
}
