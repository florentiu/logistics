using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Tms.Shared;

/// <summary>
/// Citirea câmpurilor unui JSON venit din afară: setările salvate și formularele
/// (<see cref="JsonNode"/>, în <c>FromArray</c>), liniile comenzilor și detaliile din
/// istoric (<see cref="JsonElement"/>, care nu se mai schimbă). Fiecare câmp se citește ca
/// tipul pe care ar trebui să-l aibă; unul care lipsește sau nu se poate citi ia valoarea
/// implicită dată.
/// </summary>
/// <remarks>
/// Ca în aplicația PHP: un text e număr doar dacă arată ca unul („9.5”, „ 20”, „1e3”; nu
/// „9,5”, „NaN” sau „Infinity”), iar textul unui număr e 18 → „18”, 2.0 → „2”, 2.5 → „2.5”.
/// </remarks>
public static partial class JsonFields
{
    extension(JsonNode? node)
    {
        /// <summary>Un număr („18”, 18, 9.5), sau valoarea implicită.</summary>
        public decimal ReadDecimal(decimal fallback = 0) => node is JsonValue value
            ? ReadDecimal(value.GetValueKind(), () => value.ToJsonString(), () => value.GetValue<string>(), fallback)
            : fallback;

        /// <summary>Un număr întreg (cu zecimalele tăiate), sau valoarea implicită.</summary>
        public int ReadInt32(int fallback = 0) =>
            ToInteger(node.ReadDecimal(decimal.MinValue), int.MinValue, int.MaxValue) is { } number ? (int)number : fallback;

        public long ReadInt64(long fallback = 0) =>
            ToInteger(node.ReadDecimal(decimal.MinValue), long.MinValue, long.MaxValue) ?? fallback;

        /// <summary>Un număr ca double (distanțe, coordonate, praguri), sau valoarea implicită.</summary>
        public double ReadDouble(double fallback = 0) => node is JsonValue value
            ? ReadDouble(value.GetValueKind(), () => value.ToJsonString(), () => value.GetValue<string>(), fallback)
            : fallback;

        /// <summary>Un text; un număr se citește ca text („18”), iar true ca „1”.</summary>
        public string ReadString(string fallback = "") => node is JsonValue value
            ? ReadString(value.GetValueKind(), () => value.ToJsonString(), () => value.GetValue<string>(), fallback)
            : fallback;

        /// <summary>E un număr în JSON (nu un text care arată ca un număr).</summary>
        public bool IsNumber => node is JsonValue value && value.GetValueKind() == JsonValueKind.Number;

        /// <summary>E un număr sau un text care arată ca un număr („9.5”, nu „9,5”).</summary>
        public bool IsNumeric => node is JsonValue value && value.GetValueKind() switch
        {
            JsonValueKind.Number => true,
            JsonValueKind.String => NumericText().IsMatch(value.GetValue<string>()),
            _ => false,
        };
    }

    extension(JsonElement element)
    {
        /// <summary>Câmpul cu numele dat al unui obiect; dacă lipsește, un element gol (Undefined).</summary>
        public JsonElement Field(string name) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var field) ? field : default;

        public decimal ReadDecimal(decimal fallback = 0) =>
            ReadDecimal(element.ValueKind, element.GetRawText, element.GetString, fallback);

        public double ReadDouble(double fallback = 0) =>
            ReadDouble(element.ValueKind, element.GetRawText, element.GetString, fallback);

        public int ReadInt32(int fallback = 0) =>
            ToInteger(element.ReadDecimal(decimal.MinValue), int.MinValue, int.MaxValue) is { } number ? (int)number : fallback;

        public string ReadString(string fallback = "") =>
            ReadString(element.ValueKind, element.GetRawText, element.GetString, fallback);

        /// <summary>Elementele unei liste; altceva decât o listă nu are elemente.</summary>
        public IEnumerable<JsonElement> Items() =>
            element.ValueKind == JsonValueKind.Array ? element.EnumerateArray() : [];

        public bool IsNumber => element.ValueKind == JsonValueKind.Number;
    }

    /// <summary>Textul unui număr din JSON: întregii cum sunt scriși, restul ca <see cref="Texts.Number"/> (2.0 → „2”).</summary>
    private static string NumberText(string raw) =>
        raw.AsSpan().IndexOfAny('.', 'e', 'E') < 0
            ? raw
            : Texts.Number(double.Parse(raw, NumberStyles.Float, CultureInfo.InvariantCulture));

    private static decimal ReadDecimal(JsonValueKind kind, Func<string> raw, Func<string?> text, decimal fallback) => kind switch
    {
        JsonValueKind.Number => ParseDecimal(raw(), fallback),
        JsonValueKind.String when NumericText().IsMatch(text() ?? "") => ParseDecimal(text()!.Trim(), fallback),
        _ => fallback,
    };

    private static double ReadDouble(JsonValueKind kind, Func<string> raw, Func<string?> text, double fallback) => kind switch
    {
        JsonValueKind.Number => double.Parse(raw(), NumberStyles.Float, CultureInfo.InvariantCulture),
        JsonValueKind.String when NumericText().IsMatch(text() ?? "") => double.Parse(text()!.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture),
        _ => fallback,
    };

    private static string ReadString(JsonValueKind kind, Func<string> raw, Func<string?> text, string fallback) => kind switch
    {
        JsonValueKind.String => text() ?? fallback,
        JsonValueKind.Number => NumberText(raw()),
        JsonValueKind.True => "1",
        JsonValueKind.False => "",
        _ => fallback,
    };

    private static decimal ParseDecimal(string text, decimal fallback) =>
        decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : fallback;

    private static long? ToInteger(decimal number, long min, long max) =>
        number == decimal.MinValue || number < min || number > max ? null : (long)decimal.Truncate(number);

    /// <summary>Un text care e număr (is_numeric din PHP): spații la capete, semn, zecimale, exponent.</summary>
    [GeneratedRegex(@"^[ \t\n\r\v\f]*[+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)([eE][+-]?[0-9]+)?[ \t\n\r\v\f]*$")]
    private static partial Regex NumericText();
}
