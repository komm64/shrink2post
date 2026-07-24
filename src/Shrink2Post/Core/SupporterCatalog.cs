using System.Globalization;
using System.Text.Json;

namespace Shrink2Post.Core;

internal sealed record SupporterData(
    IReadOnlyList<string> Names,
    DateTimeOffset? GeneratedAt);

internal static class SupporterCatalog
{
    public static SupporterData Load()
        => LoadFromDirectory(AppContext.BaseDirectory);

    internal static SupporterData LoadFromDirectory(string baseDirectory)
    {
        string path = Path.Combine(baseDirectory, "data", "supporters.json");
        if (!File.Exists(path))
        {
            return new SupporterData([], null);
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement root = document.RootElement;
            if (!root.TryGetProperty("names", out JsonElement namesElement)
                || namesElement.ValueKind is not JsonValueKind.Array)
            {
                return new SupporterData([], null);
            }

            var names = namesElement
                .EnumerateArray()
                .Where(element => element.ValueKind is JsonValueKind.String)
                .Select(element => element.GetString()?.Trim())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Cast<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            DateTimeOffset? generatedAt = null;
            if (root.TryGetProperty("generated_at", out JsonElement generatedElement)
                && DateTimeOffset.TryParse(
                    generatedElement.GetString(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out DateTimeOffset parsedDate))
            {
                generatedAt = parsedDate;
            }

            return new SupporterData(names, generatedAt);
        }
        catch (JsonException)
        {
            return new SupporterData([], null);
        }
        catch (IOException)
        {
            return new SupporterData([], null);
        }
    }
}
