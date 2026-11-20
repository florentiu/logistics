using System.Text.Json.Nodes;
using Tms.Shared;

namespace Tms.Labels;

/// <summary>
/// O valoare de pe foaie care e număr când vine din comandă (greutatea 9, oprirea 3) și text
/// când e scrisă de mână („9,5”, „2a”). Rămâne așa și în JSON.
/// </summary>
public readonly record struct LabelValue
{
    private readonly double? number;
    private readonly string? text;

    private LabelValue(double? number, string? text)
    {
        this.number = number;
        this.text = text;
    }

    public static LabelValue FromDouble(double number) => new(number, null);

    public static LabelValue FromString(string text) => new(null, text);

    public static implicit operator LabelValue(double number) => FromDouble(number);

    public static implicit operator LabelValue(string text) => FromString(text);

    /// <summary>Cum se scrie pe foaie și cum se compară: numărul fără zecimale inutile („9”), textul cum e.</summary>
    public override string ToString() => text ?? (number is { } value ? Texts.Number(value) : "");

    public JsonNode ToJson() => text is not null ? JsonValue.Create(text) : JsonValue.Create(number ?? 0);
}
