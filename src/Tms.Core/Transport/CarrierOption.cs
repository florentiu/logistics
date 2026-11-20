using System.Globalization;
using System.Text.Json.Nodes;

namespace Tms.Transport;

/// <summary>
/// O opțiune a integrării unui transportator, fără secrete: un număr (la Innoship,
/// courierId și serviceId) sau un text (location). Rămâne număr sau text și în JSON.
/// </summary>
public readonly record struct CarrierOption
{
    private readonly int? number;
    private readonly string? text;

    private CarrierOption(int? number, string? text)
    {
        this.number = number;
        this.text = text;
    }

    public static CarrierOption FromInt32(int number) => new(number, null);

    public static CarrierOption FromString(string text) => new(null, text);

    public static implicit operator CarrierOption(int number) => FromInt32(number);

    public static implicit operator CarrierOption(string text) => FromString(text);

    public bool IsNumber => number is not null;

    /// <summary>Ca număr întreg: numărul, textul citit ca număr, sau null dacă nu e număr.</summary>
    public int? ToInt32() =>
        number ?? (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : null);

    /// <summary>Ca text: textul, sau numărul scris („7”).</summary>
    public override string ToString() => number?.ToString(CultureInfo.InvariantCulture) ?? text ?? "";

    public JsonValue ToJson() => number is int value ? JsonValue.Create(value) : JsonValue.Create(text ?? "");
}
