using CarSellingAndRental.Helpers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace CarSellingAndRental.Services.AdminAi;

/// <summary>Writes descriptions with the free local model through Ollama, rewriting them if the fact check fails.</summary>
public class OllamaDescriptionWriter : ICarDescriptionWriter
{
    private readonly HttpClient http;
    private readonly IConfiguration config;
    private readonly ILogger<OllamaDescriptionWriter> logger;

    public OllamaDescriptionWriter(HttpClient http, IConfiguration config, ILogger<OllamaDescriptionWriter> logger)
    {
        this.http = http;
        this.config = config;
        this.logger = logger;
        _model = config["Ollama:Model"] ?? "qwen2.5:3b";
    }

    private readonly string _model;

    public async Task<DescriptionResult> WriteAsync(CarFacts facts, CancellationToken ct)
    {
        var messages = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = DescriptionRules.Prompt(facts) });
        var text = "";
        var problems = new List<string>();

        for (var attempt = 1; attempt <= DescriptionRules.MaxAttempts; attempt++)
        {
            text = DescriptionRules.Clean(await ChatAsync(messages, ct));
            problems = DescriptionRules.Check(text, facts);
            logger.LogInformation("Description attempt {Attempt}: {Problems}", attempt, problems.Count == 0 ? "ok" : string.Join("; ", problems));
            if (problems.Count == 0) break;

            // Show the model its own text and what was wrong with it.
            messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = text });
            messages.Add(new JsonObject { ["role"] = "user", ["content"] = DescriptionRules.FixRequest(problems) });
        }

        return new DescriptionResult(text, problems);
    }

    private async Task<string> ChatAsync(JsonArray messages, CancellationToken ct)
    {
        var request = new JsonObject
        {
            ["model"] = _model,
            ["stream"] = false,
            ["keep_alive"] = "30m",
            ["messages"] = messages.DeepClone(),
            ["options"] = OllamaSettings.Options(config, 0.6),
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
            throw new AdminAiUnavailableException("The local AI model took too long to answer. Please try again.", ex);
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Ollama returned {Status}: {Body}", (int)response.StatusCode, body);
            throw new AdminAiUnavailableException(body.Contains("not found", StringComparison.OrdinalIgnoreCase)
                ? $"The AI model '{_model}' isn't downloaded yet. Run: ollama pull {_model}"
                : "The local AI engine returned an error. Please try again.");
        }

        return JsonNode.Parse(body)?["message"]?["content"]?.GetValue<string>() ?? "";
    }
}
