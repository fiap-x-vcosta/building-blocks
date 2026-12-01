using System.Text.Json;
using BuildingBlocks.Events;

namespace BuildingBlocks.Messaging;

internal static class PubSubFilterAttributes
{
    private static readonly string[] FilterKeys = ["etapa", "resultado", "status"];

    public static void CopyFromData<TData>(TData data, IDictionary<string, string> attributes)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(attributes);

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(data, EventJson.Options));
        foreach (var key in FilterKeys)
        {
            if (!document.RootElement.TryGetProperty(key, out var property)
                || property.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var value = property.GetString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                attributes[key] = value;
            }
        }
    }
}
