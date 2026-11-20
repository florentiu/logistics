using System.Text.Json;
using Tms.Settings;
using Tms.Shared;

namespace Tms.Tests.Support;

/// <summary>
/// Datele fixe ale testelor (tests/Support/fixtures/, aceleași ca pentru PHP): 3 dube și
/// comenzile din 12–18.11.2026, până la 17:00. Planul zilei fixe = comenzile de la 17.11,
/// 16:00 până la 18.11, 16:00.
/// </summary>
public static class TestData
{
    /// <summary>18.11.2026, 17:00, ora României.</summary>
    public static readonly DateTime Now = new(2026, 11, 18, 17, 0, 0);

    /// <summary>Rândurile tabelei vehicles.</summary>
    public static IReadOnlyList<Row> Fleet() => Read("fleet");

    /// <summary>Rândurile tabelei orders, în ordinea primirii.</summary>
    /// <param name="phone">Telefonul de contact pus pe toate (vine din ERP), sau fără telefon.</param>
    public static IReadOnlyList<Row> Orders(string? phone = null) => Read("orders", phone is null ? null : new() { ["phone"] = phone });

    /// <summary>Firma de test, cu toate datele (expeditorul de pe foi).</summary>
    public static Company Company() =>
        new(Name: "Firma Test SRL", Cui: "12345678", Street: "Str. Depozitului", Number: "7", PostalCode: "010101");

    private static List<Row> Read(string name, Dictionary<string, object?>? extra = null)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "tests", "Support", "fixtures", $"{name}.json")));

        return
        [
            .. document.RootElement.EnumerateArray().Select(row =>
            {
                var columns = row.EnumerateObject().ToDictionary(c => c.Name, c => Value(c.Value));
                foreach (var (column, value) in extra ?? [])
                {
                    columns[column] = value;
                }

                return new Row(columns);
            }),
        ];
    }

    /// <summary>O valoare ca din bază: text, număr întreg sau cu zecimale, bool, NULL; JSON-ul rămâne JSON.</summary>
    private static object? Value(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number when value.TryGetInt64(out var whole) => whole,
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        _ => value.Clone(),
    };
}
