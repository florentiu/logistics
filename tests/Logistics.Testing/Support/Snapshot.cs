using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;

namespace Logistics.Tests.Support;

/// <summary>
/// Instantaneele rezultatelor: JSON-ul formatat se compară cu
/// <c>tests/Support/snapshots/{nume}.json</c>, cu aceeași codare pentru șiruri.
/// </summary>
/// <remarks>
/// La o diferență, rezultatul se scrie alături, în <c>{nume}.received.json</c> (ignorat de git),
/// ca să se vadă diferența întreagă. O schimbare voită se acceptă cu <c>LOGISTICS_UPDATE_SNAPSHOTS=1</c>:
/// rezultatele devin instantaneele noi, iar diferența se citește în git înainte de commit.
/// </remarks>
public static class Snapshot
{
    public const string UpdateVariable = "LOGISTICS_UPDATE_SNAPSHOTS";

    private static readonly JsonSerializerOptions Written = new()
    {
        WriteIndented = true,
        IndentSize = 4,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public static void Matches(string name, JsonNode? result)
    {
        var directory = Path.Combine(Repository.Root, "tests", "Support", "snapshots");
        var file = Path.Combine(directory, $"{name}.json");
        var received = Path.Combine(directory, $"{name}.received.json");
        var actual = Format(result);

        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(file, actual);
            File.Delete(received);

            return;
        }
        var expected = File.Exists(file) ? File.ReadAllText(file).ReplaceLineEndings("\n") : "";
        if (expected.Length > 0 && expected != actual)
        {
            // DateTimeOffset scrie «+» literal, iar aceeași valoare citită din HTTP e un șir.
            expected = Format(JsonNode.Parse(expected));
            actual = Format(JsonNode.Parse(actual));
        }
        if (expected == actual)
        {
            File.Delete(received);

            return;
        }

        File.WriteAllText(received, actual);
        Assert.Fail($"Rezultatul diferă de instantaneul {name}.json (rezultatul întreg: {name}.received.json). {FirstDifference(expected, actual)}");
    }

    private static string Format(JsonNode? result) => (result?.ToJsonString(Written) ?? "null") + "\n";

    private static string FirstDifference(string expected, string actual)
    {
        var (e, a) = (expected.Split('\n'), actual.Split('\n'));
        var line = Enumerable.Range(0, Math.Max(e.Length, a.Length)).First(i => i >= e.Length || i >= a.Length || e[i] != a[i]);

        return $"Primul rând diferit, {line + 1}:\n  așteptat: {(line < e.Length ? e[line].Trim() : "(nimic)")}\n  primit:   {(line < a.Length ? a[line].Trim() : "(nimic)")}";
    }
}
