using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tms.Tests.Support;

/// <summary>
/// Compară un rezultat cu fișierul de referință din tests/Support/golden/. Fișierele sunt
/// cele generate de PHP înainte de migrare, deci .NET trebuie să dea exact ce a dat PHP.
/// </summary>
/// <remarks>
/// Se compară valorile JSON, nu textul: cheile în aceeași ordine, textele la fel, numerele
/// după valoare (PHP scrie 207.0, .NET 207). Singura îngăduință: PHP scrie [] și pentru un
/// obiect gol, deci [] și {} goale sunt la fel.
/// </remarks>
public static class Golden
{
    /// <summary>Cu <c>TMS_UPDATE_GOLDEN=1</c>, referința se rescrie cu rezultatul (după o schimbare voită), în loc să se compare.</summary>
    public const string UpdateVariable = "TMS_UPDATE_GOLDEN";

    private static readonly JsonSerializerOptions Written = new()
    {
        WriteIndented = true,
        IndentSize = 4,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All),
    };

    public static void AssertMatches(string name, JsonNode? actual)
    {
        var file = Path.Combine(Repository.Root, "tests", "Support", "golden", $"{name}.json");
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(file, (actual?.ToJsonString(Written) ?? "null") + "\n");

            return;
        }
        var expected = JsonNode.Parse(File.ReadAllText(file));

        if (Difference(expected, actual, "$") is { } difference)
        {
            Assert.Fail($"Rezultatul diferă de referința {name}.json la {difference}");
        }
    }

    /// <summary>
    /// Foile ca în referință. Codurile QR sunt SVG-uri lungi, așa că se păstrează doar amprenta lor
    /// (SHA-1), pusă prima, ca în PHP.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA5350",
        Justification = "SHA-1 e doar amprenta din fișierele de referință făcute de PHP, nu o semnătură.")]
    public static JsonArray WithoutQr(IEnumerable<Tms.Labels.ParcelLabel> labels) =>
    [
        .. labels.Select(label =>
        {
            var json = label.ToJson();
            var sheet = new JsonObject { ["qr"] = Convert.ToHexStringLower(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(label.Qr))) };
            foreach (var key in json.Select(p => p.Key).Where(k => k != "qr").ToList())
            {
                var value = json[key];
                json.Remove(key);
                sheet[key] = value;
            }

            return (JsonNode?)sheet;
        }),
    ];

    /// <summary>Unde diferă (calea și cele două valori), sau null dacă sunt la fel.</summary>
    public static string? Difference(JsonNode? expected, JsonNode? actual, string path = "$") => (expected, actual) switch
    {
        (null, null) => null,
        (JsonArray { Count: 0 }, JsonObject { Count: 0 }) => null,
        (JsonObject e, JsonObject a) => ObjectDifference(e, a, path),
        (JsonArray e, JsonArray a) => ArrayDifference(e, a, path),
        (JsonValue e, JsonValue a) when SameValue(e, a) => null,
        _ => $"{path}: așteptat {Show(expected)}, primit {Show(actual)}",
    };

    private static string? ObjectDifference(JsonObject expected, JsonObject actual, string path)
    {
        var expectedKeys = expected.Select(p => p.Key).ToList();
        var actualKeys = actual.Select(p => p.Key).ToList();
        if (!expectedKeys.SequenceEqual(actualKeys, StringComparer.Ordinal))
        {
            return $"{path}: cheile diferă\n  așteptat: {string.Join(", ", expectedKeys)}\n  primit:   {string.Join(", ", actualKeys)}";
        }

        return expectedKeys
            .Select(key => Difference(expected[key], actual[key], $"{path}[\"{key}\"]"))
            .FirstOrDefault(d => d is not null);
    }

    private static string? ArrayDifference(JsonArray expected, JsonArray actual, string path)
    {
        for (var i = 0; i < Math.Min(expected.Count, actual.Count); i++)
        {
            if (Difference(expected[i], actual[i], $"{path}[{i}]") is { } difference)
            {
                return difference;
            }
        }

        return expected.Count == actual.Count ? null : $"{path}: așteptat {expected.Count} elemente, primit {actual.Count}";
    }

    private static bool SameValue(JsonValue expected, JsonValue actual) => (expected.GetValueKind(), actual.GetValueKind()) switch
    {
        (JsonValueKind.Number, JsonValueKind.Number) => SameNumber(expected.ToJsonString(), actual.ToJsonString()),
        // ca text JSON: și o valoare încă necitită ca text (un moment, o dată) se compară cum ar pleca în API
        (JsonValueKind.String, JsonValueKind.String) => JsonNode.Parse(expected.ToJsonString())!.GetValue<string>() == JsonNode.Parse(actual.ToJsonString())!.GetValue<string>(),
        var (e, a) => e == a && e is JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null,
    };

    private static bool SameNumber(string expected, string actual) =>
        decimal.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var e)
        && decimal.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
            ? e == a
            : double.Parse(expected, CultureInfo.InvariantCulture).Equals(double.Parse(actual, CultureInfo.InvariantCulture));

    private static string Show(JsonNode? node)
    {
        var json = node?.ToJsonString() ?? "null";

        return json.Length > 200 ? json[..200] + "…" : json;
    }
}
