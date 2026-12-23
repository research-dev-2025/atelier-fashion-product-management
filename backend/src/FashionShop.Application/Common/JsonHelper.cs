using System.Text.Json;

namespace FashionShop.Application.Common;

public static class JsonHelper
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static Dictionary<string, string> ParseAttributes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new Dictionary<string, string>();

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, Options)
                   ?? new Dictionary<string, string>();
        }
        catch
        {
            return new Dictionary<string, string>();
        }
    }

    public static string SerializeAttributes(IDictionary<string, string>? attributes)
    {
        if (attributes is null || attributes.Count == 0)
            return "{}";

        var cleaned = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in attributes)
        {
            var trimmedKey = key?.Trim();
            if (!string.IsNullOrWhiteSpace(trimmedKey))
            {
                cleaned[trimmedKey] = value?.Trim() ?? string.Empty;
            }
        }

        return JsonSerializer.Serialize(cleaned, Options);
    }

    public static IReadOnlyList<string> ParseStringList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Array.Empty<string>();

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, Options) ?? new List<string>();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public static string SerializeStringList(IEnumerable<string>? items)
    {
        if (items is null)
            return "[]";

        var cleaned = items
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return JsonSerializer.Serialize(cleaned, Options);
    }
}
