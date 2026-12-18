using System.Text.Json.Nodes;

namespace CarSellingAndRental.Services;

/// <summary>Shared Ollama request options read from configuration.</summary>
public static class OllamaSettings
{
    /// <summary>
    /// Builds the "options" object for an Ollama request. "Ollama:NumGpu" sets how many model layers go to the GPU:
    /// 0 = CPU only (needed on old or small GPUs, where Ollama's GPU runner crashes with 0xc0000005);
    /// leave it empty to let Ollama decide.
    /// </summary>
    public static JsonObject Options(IConfiguration config, double temperature, int? numCtx = 8192)
    {
        var options = new JsonObject { ["temperature"] = temperature };
        if (numCtx is not null) options["num_ctx"] = numCtx;
        if (int.TryParse(config["Ollama:NumGpu"], out var numGpu)) options["num_gpu"] = numGpu;
        return options;
    }
}
