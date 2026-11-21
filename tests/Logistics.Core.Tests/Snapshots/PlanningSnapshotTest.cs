using System.Text.Json.Nodes;
using Logistics.Planning;
using Logistics.Settings;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Snapshots;

/// <summary>
/// Planificarea, față de instantaneele ei (tests/Support/snapshots), în memorie, pe datele fixe
/// și cu ceasul la 18.11.2026, 17:00. Ziua confirmată (zi-confirmata) citește tabelele, deci e
/// în Logistics.Web.Tests.
/// </summary>
public sealed class PlanningSnapshotTest
{
    [Fact]
    public async Task PlanWithMoves()
    {
        var service = new InMemoryCore().Service();
        var moves = await InMemoryCore.MoveLikeFixture(service);
        var plan = await service.PlanAsync();

        Assert.Equal(moves.Count, plan.MovesCount);
        Snapshot.Matches("plan-cu-mutari", plan.ToJson());
    }

    [Fact]
    public async Task PlanWithoutMoves()
    {
        var service = new InMemoryCore().Service();
        await InMemoryCore.MoveLikeFixture(service);
        await service.ClearMovesAsync();

        Snapshot.Matches("plan-fara-mutari", (await service.PlanAsync()).ToJson());
    }

    [Fact]
    public async Task MoveTargets()
    {
        var service = new InMemoryCore().Service();
        string?[] targets = [null, "", "flota", "platforma", "curier", "neplanificat", "maine", "vehicle:v1", "vehicle:v9", "xyz"];

        var checks = new JsonArray();
        foreach (var target in targets)
        {
            checks.Add(new JsonArray(target, await service.IsTargetAsync(target)));
        }
        Snapshot.Matches("tinte-mutari", checks);

        var numbers = InMemoryCore.WindowNumbers();
        await service.MoveAsync([numbers[1], numbers[2]], MoveTarget.ToCarrier("curier"));
        await service.MoveAsync([numbers[2]], null);
        Assert.Equal([KeyValuePair.Create(numbers[1], "curier")], (await service.MovesAsync()).Select(m => KeyValuePair.Create(m.Key, m.Value.ToString())));
    }

    [Fact]
    public void Locations() => Snapshot.Matches("localitati", new JsonObject
    {
        ["cities"] = new JsonArray([.. Geo.Locations.CityNames().Select(name => (JsonNode?)name)]),
        ["depot"] = Depot.Locate("nu există").ToJson(),
    });
}
