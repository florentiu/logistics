using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tms.Shared;

/// <summary>
/// Citirea câmpurilor unui JSON venit din afară: setările salvate și formularele
/// (<see cref="JsonNode"/>, în <c>FromArray</c>), liniile comenzilor și detaliile din
/// istoric (<see cref="JsonElement"/>, care nu se mai schimbă). Fiecare câmp se citește ca
/// tipul pe care ar trebui să-l aibă; unul care lipsește sau nu se poate citi ia valoarea
/// implicită dată.
/// </summary>
/// <remarks>
/// Textul unui număr e cel pe care îl scrie și PHP: 18 → „18”, 2.0 → „2”, 2.5 → „2.5”.
/// </remarks>
public static class JsonFields
{
    extension(JsonNode? node)
    {
        /// <summary>Un număr („18”, 18, 9.5), sau valoarea implicită.</summary>
        public decimal ReadDecimal(decimal fallback = 0) => node is JsonValue value
            ? ReadDecimal(value.GetValueKind(), () => value.ToJsonString(), () => value.GetValue<string>(), fallback)
            : fallback;

        /// <summary>Un număr întreg (cu zecimalele tăiate), sau valoarea implicită.</summary>
        public int ReadInt32(int fallback = 0) => ToInt32(node.ReadDecimal(decimal.MinValue), fallback);

        /// <summary>Un număr ca double (distanțe, coordonate), sau valoarea implicită.</summary>
        public double ReadDouble(double fallback = 0) => node is JsonValue value
            ? ReadDouble(value.GetValueKind(), () => value.ToJsonString(), () => value.GetValue<string>(), fallback)
            : fallback;

        /// <summary>Un text; un număr se citește ca text („18”), iar true ca „1”.</summary>
        public string ReadString(string fallback = "") => node is JsonValue value
            ? ReadString(value.GetValueKind(), () => value.ToJsonString(), () => value.GetValue<string>(), fallback)
            : fallback;

        /// <summary>E un număr în JSON (nu un text care arată ca un număr).</summary>
        public bool IsNumber => node is JsonValue value && value.GetValueKind() == JsonValueKind.Number;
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

        public int ReadInt32(int fallback = 0) => ToInt32(element.ReadDecimal(decimal.MinValue), fallback);

        public string ReadString(string fallback = "") =>
            ReadString(element.ValueKind, element.GetRawText, element.GetString, fallback);

        /// <summary>Elementele unei liste; altceva decât o listă nu are elemente.</summary>
        public IEnumerable<JsonElement> Items() =>
            element.ValueKind == JsonValueKind.Array ? element.EnumerateArray() : [];

        public bool IsNumber => element.ValueKind == JsonValueKind.Number;
    }

    /// <summary>Textul unui număr din JSON: întregii cum sunt scriși, restul cu 14 cifre semnificative (2.0 → „2”).</summary>
    private static string NumberText(string raw) =>
        raw.AsSpan().IndexOfAny('.', 'e', 'E') < 0
            ? raw
            : double.Parse(raw, NumberStyles.Float, CultureInfo.InvariantCulture).ToString("G14", CultureInfo.InvariantCulture);

    private static decimal ReadDecimal(JsonValueKind kind, Func<string> raw, Func<string?> text, decimal fallback) => kind switch
    {
        JsonValueKind.Number => ParseDecimal(raw(), fallback),
        JsonValueKind.String => ParseDecimal(text() ?? "", fallback),
        _ => fallback,
    };

    private static double ReadDouble(JsonValueKind kind, Func<string> raw, Func<string?> text, double fallback) => kind switch
    {
        JsonValueKind.Number => ParseDouble(raw(), fallback),
        JsonValueKind.String => ParseDouble(text() ?? "", fallback),
        _ => fallback,
    };

    private static double ParseDouble(string text, double fallback) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : fallback;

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

    private static int ToInt32(decimal number, int fallback) =>
        number == decimal.MinValue || number < int.MinValue || number > int.MaxValue ? fallback : (int)decimal.Truncate(number);
}
