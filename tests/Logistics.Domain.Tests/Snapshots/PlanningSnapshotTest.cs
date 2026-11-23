using System.Text.Json.Nodes;
using Logistics.Planning.Domain;
using Logistics.Settings.Domain;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Snapshots;

/// <summary>
/// Destinațiile pentru mutări și localitățile, pe datele fixe din tests/Support/snapshots.
/// </summary>
public sealed class PlanningSnapshotTest
{
    [Fact]
    public async Task MoveTargets()
    {
        var service = new InMemoryDomain().Service();
        string?[] targets = [null, "", "flota", "platforma", "curier", "neplanificat", "maine", "vehicle:v1", "vehicle:v9", "xyz"];

        var checks = new JsonArray();
        foreach (var target in targets)
        {
            checks.Add(new JsonArray(target, await service.IsTargetAsync(target)));
        }
        Snapshot.Matches("tinte-mutari", checks);

        var numbers = InMemoryDomain.WindowNumbers();
        await service.MoveAsync([numbers[1], numbers[2]], MoveTarget.ToCarrier("curier"));
        await service.MoveAsync([numbers[2]], null);
        Assert.Equal([KeyValuePair.Create(numbers[1], "curier")], (await service.MovesAsync()).Select(m => KeyValuePair.Create(m.Key, m.Value.ToString())));
    }

    [Fact]
    public void Locations() => Snapshot.Matches("localitati", new JsonObject
    {
        ["cities"] = new JsonArray([.. Kernel.Geo.Locations.CityNames().Select(name => (JsonNode?)name)]),
        ["depot"] = Depot.Locate("nu există").ToJson(),
    });
}
