using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Logistics.Shipping.Domain.Innoship;

/// <summary>
/// Un cod pe care Innoship îl poate trimite ca text („1234567890”) sau ca număr (1234567890):
/// AWB-ul. Se citește mereu ca text, așa cum a venit.
/// </summary>
internal sealed class TextOrNumberConverter : JsonConverter<string?>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.String => reader.GetString(),
        JsonTokenType.Number => reader.TryGetInt64(out var whole)
            ? whole.ToString(CultureInfo.InvariantCulture)
            : reader.GetDecimal().ToString(CultureInfo.InvariantCulture),
        JsonTokenType.Null => null,
        _ => throw new JsonException($"Se aștepta un text sau un număr, nu {reader.TokenType}."),
    };

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}
