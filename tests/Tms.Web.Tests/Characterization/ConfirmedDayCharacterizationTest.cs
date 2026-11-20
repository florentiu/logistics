using System.Text.Json.Nodes;
using Tms.Planning;
using Tms.Tests.Support;
using Tms.Transport;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Characterization;

/// <summary>
/// Ziua confirmată, din tabelele plans și plan_items, față de ce a fotografiat PHP în
/// zi-confirmata.json (<c>PlanningCharacterizationTest::testConfirmedPastDayAndLookups</c>).
/// Restul planificării se verifică în memorie, în testele nucleului.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ConfirmedDayCharacterizationTest(TestDatabase database) : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ConfirmedPastDayAndLookups()
    {
        var tms = new DbTms(database.Database);

        // ieri la 18:40 dispecerul a trimis prin platformă ce nu a încăput și a confirmat
        var yesterday = tms.Service(TestClock.At(new DateTime(2026, 11, 17, 18, 40, 0)));
        var open = (await yesterday.PlanAsync()).Plan.Numbers(Method.Neplanificat);
        await yesterday.MoveAsync(open, MoveTarget.ToCarrier("platforma"));
        await yesterday.ConfirmAsync();

        var planning = tms.Service();

        var items = await database.RowsAsync("SELECT * FROM plan_items ORDER BY order_number");
        var plans = await database.RowsAsync("SELECT * FROM plans");

        var day = await planning.PlanAsync();
        var lookup = tms.Lookup;
        string[] sample =
        [
            items[0]!["order_number"]!.GetValue<string>(),
            items[3]!["order_number"]!.GetValue<string>(),
            day.Plan.Orders[0].Order.Number,
            day.Tomorrow.Count > 0 ? day.Tomorrow[0].Number : "lipsă",
            "CMD-99999",
        ];
        var methods = new JsonObject();
        foreach (var method in new[] { "flota", "platforma", "curier", "neplanificat", "maine" })
        {
            methods[method] = new JsonArray([.. (await lookup.NumbersWithAsync(day, method)).Select(n => (JsonNode?)n)]);
        }

        Golden.AssertMatches("zi-confirmata", new JsonObject
        {
            ["plans"] = plans,
            ["items"] = items,
            ["byMethod"] = methods,
            ["transportFor"] = new JsonObject((await lookup.FindAsync(day, sample)).Select(t => KeyValuePair.Create(t.Key, (JsonNode?)t.Value.ToJson()))),
        });
    }
}
