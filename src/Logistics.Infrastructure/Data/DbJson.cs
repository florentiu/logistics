using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;

namespace Logistics.Infrastructure.Data;

/// <summary>
/// Documentele din coloanele de text json (detaliile din istoric, setările, corecturile foilor):
/// scrise cu literele românești ca atare și citite înapoi ca <see cref="JsonElement"/>, care nu se
/// mai schimbă.
/// </summary>
internal static class DbJson
{
    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    public static string Text(JsonNode node) => node.ToJsonString(Readable);

    public static string Text(JsonElement element) => JsonSerializer.Serialize(element, Readable);

    public static JsonElement Parse(string text)
    {
        using var document = JsonDocument.Parse(text);

        return document.RootElement.Clone();
    }

    public static JsonElement? ParseOrNull(string? text) => text is null ? null : Parse(text);
}
