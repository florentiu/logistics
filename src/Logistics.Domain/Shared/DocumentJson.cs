using System.Text.Json;
using System.Text.Json.Serialization;

namespace Logistics.Domain.Shared;

/// <summary>
/// Cum se scriu și se citesc documentele aplicației (setările firmei, coletele și liniile
/// comenzilor): System.Text.Json, cu cheile camelCase, fără câmpurile goale (null).
/// </summary>
public static class DocumentJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Documentul din text; unul gol („null”) nu e un document.</summary>
    public static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException($"Documentul nu e un {typeof(T).Name}.");

    /// <summary>Documentul dintr-un element JSON deja citit.</summary>
    public static T Read<T>(JsonElement json) => json.Deserialize<T>(Options) ?? throw new JsonException($"Documentul nu e un {typeof(T).Name}.");
}
