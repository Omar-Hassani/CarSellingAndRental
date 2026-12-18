using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CarSellingAndRental.Helpers;

// .NET 7 versions of two System.Text.Json features that only arrived in .NET 8.

public static class JsonNodeCompat
{
    /// <summary>A full copy of a JSON node (same as JsonNode.DeepClone() in .NET 8).</summary>
    public static JsonNode DeepClone(this JsonNode node) => JsonNode.Parse(node.ToJsonString())!;
}

/// <summary>snake_case property names (same as JsonNamingPolicy.SnakeCaseLower in .NET 8): "PricePerDay" -> "price_per_day".</summary>
public sealed class SnakeCaseLowerNamingPolicy : JsonNamingPolicy
{
    public static readonly SnakeCaseLowerNamingPolicy Instance = new();

    public override string ConvertName(string name)
    {
        var sb = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                // A new word starts at an upper-case letter after a lower-case letter or digit,
                // or before a lower-case letter in an acronym ("HTTPServer" -> "http_server").
                var newWord = i > 0 && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1])
                    || (i + 1 < name.Length && char.IsLower(name[i + 1]) && char.IsUpper(name[i - 1])));
                if (newWord && sb.Length > 0 && sb[^1] != '_') sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
