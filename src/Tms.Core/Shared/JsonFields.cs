using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tms.Shared;

/// <summary>
/// Citirea câmpurilor unui JSON venit din afară (setările salvate, formularele) în
/// <c>FromArray</c>: fiecare câmp se citește ca tipul pe care ar trebui să-l aibă. Unul
/// care lipsește sau nu se poate citi ia valoarea implicită dată.
/// </summary>
public static class JsonFields
{
    extension(JsonNode? node)
    {
        /// <summary>Un număr („18”, 18, 9.5), sau valoarea implicită.</summary>
        public decimal ReadDecimal(decimal fallback = 0) => node switch
        {
            JsonValue value when value.GetValueKind() == JsonValueKind.Number => ParseNumber(value.ToJsonString(), fallback),
            JsonValue value when value.GetValueKind() == JsonValueKind.String => ParseNumber(value.GetValue<string>(), fallback),
            _ => fallback,
        };

        /// <summary>Un număr întreg (cu zecimalele tăiate), sau valoarea implicită.</summary>
        public int ReadInt32(int fallback = 0)
        {
            var number = node.ReadDecimal(decimal.MinValue);

            return number == decimal.MinValue || number < int.MinValue || number > int.MaxValue
                ? fallback
                : (int)decimal.Truncate(number);
        }

        /// <summary>Un text; un număr se citește ca text („18”), iar true ca „1”.</summary>
        public string ReadString(string fallback = "") => node switch
        {
            JsonValue value => value.GetValueKind() switch
            {
                JsonValueKind.String => value.GetValue<string>(),
                JsonValueKind.Number => value.ToJsonString(),
                JsonValueKind.True => "1",
                JsonValueKind.False => "",
                _ => fallback,
            },
            _ => fallback,
        };

        /// <summary>E un număr în JSON (nu un text care arată ca un număr).</summary>
        public bool IsNumber => node is JsonValue value && value.GetValueKind() == JsonValueKind.Number;
    }

    private static decimal ParseNumber(string text, decimal fallback) =>
        decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : fallback;
}
