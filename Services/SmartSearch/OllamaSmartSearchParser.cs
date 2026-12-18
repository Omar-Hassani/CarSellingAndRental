using System.Net.Http.Json;
using System.Text.Json.Nodes;
using CarSellingAndRental.Models;

namespace CarSellingAndRental.Services.SmartSearch;

/// <summary>Smart search with the free local model (Ollama structured output: the reply must match a JSON schema).</summary>
public class OllamaSmartSearchParser : ISmartSearchParser
{
    private readonly HttpClient http;
    private readonly IConfiguration config;
    private readonly ILogger<OllamaSmartSearchParser> logger;

    public OllamaSmartSearchParser(HttpClient http, IConfiguration config, ILogger<OllamaSmartSearchParser> logger)
    {
        this.http = http;
        this.config = config;
        this.logger = logger;
        _model = config["Ollama:Model"] ?? "qwen2.5:3b";
    }

    private readonly string _model;

    public async Task<CarFilterViewModel> ParseAsync(string text, SmartSearchContext context, CancellationToken ct)
    {
        var request = new JsonObject
        {
            ["model"] = _model,
            ["stream"] = false,
            ["keep_alive"] = "30m",
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = SmartSearchForm.InstructionsFor(context) },
                new JsonObject { ["role"] = "user", ["content"] = text }),
            ["format"] = SmartSearchForm.Schema(),
            // Same context size as the assistant so Ollama doesn't reload the model between the two features.
            ["options"] = OllamaSettings.Options(config, 0),
        };

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync("api/chat", request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new SmartSearchUnavailableException("The local AI engine (Ollama) isn't running.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new SmartSearchUnavailableException("The local AI model took too long to answer.", ex);
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Ollama smart search returned {Status}: {Body}", (int)response.StatusCode, body);
            throw new SmartSearchUnavailableException("The local AI engine returned an error.");
        }

        var json = JsonNode.Parse(body)?["message"]?["content"]?.GetValue<string>() ?? "{}";
        logger.LogInformation("Smart search \"{Text}\" -> {Json}", text, json.ReplaceLineEndings(" "));
        return SmartSearchForm.ToFilter(json, text, context);
    }
}
