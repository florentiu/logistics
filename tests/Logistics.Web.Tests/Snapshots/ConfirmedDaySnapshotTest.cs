using System.Text.Json.Nodes;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings.Transport;
using Logistics.Tests.Support;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Snapshots;

/// <summary>
/// Ziua confirmată, din tabelele plans și plan_items, față de instantaneul zi-confirmata.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ConfirmedDaySnapshotTest(TestDatabase database) : IAsyncLifetime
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
        var core = new DbDomain(database.Context);

        // ieri la 18:40 dispecerul a trimis prin platformă ce nu a încăput și a confirmat
        var yesterday = core.Service(TestClock.At(new DateTime(2026, 11, 17, 18, 40, 0)));
        var open = (await yesterday.PlanAsync()).Plan.Numbers(Method.Neplanificat);
        await yesterday.MoveAsync(open, MoveTarget.ToCarrier("platforma"));
        await yesterday.ConfirmAsync();

        var planning = core.Service();

        // fără id: după golirea bazei, id-urile nu mai pornesc de la 1
        var items = await database.RowsAsync(db => db.PlanItems.OrderBy(item => item.OrderNumber)
            .Select(item => new { item.PlanDate, item.OrderNumber, item.Method, item.VehicleId, item.Stop, item.Reason }));
        var plans = await database.RowsAsync(db => db.Plans.Select(plan => new { plan.PlanDate, plan.ConfirmedAt }));

        var day = await planning.PlanAsync();
        var lookup = core.Lookup;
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

        Snapshot.Matches("zi-confirmata", new JsonObject
        {
            ["plans"] = plans,
            ["items"] = items,
            ["byMethod"] = methods,
            ["transportFor"] = new JsonObject((await lookup.FindAsync(day, sample)).Select(t => KeyValuePair.Create(t.Key, (JsonNode?)t.Value.ToJson()))),
        });
    }
}
