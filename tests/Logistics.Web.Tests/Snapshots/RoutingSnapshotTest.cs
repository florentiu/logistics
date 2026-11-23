using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.Geo;
using Logistics.Domain.Planning.Routing;
using Logistics.Infrastructure.Planning;
using Logistics.Infrastructure.Routing;
using Logistics.Tests.Support;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Snapshots;

/// <summary>
/// Rutarea cu cache-ul din bază (road_distances, road_routes), față de instantaneul rutare,
/// același cu al testului logicii (cache-ul în memorie): rândurile se scriu direct în
/// tabele. Serverul de rutare nu răspunde în teste.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class RoutingSnapshotTest(TestDatabase database) : IAsyncLifetime
{
    private static readonly Point A = new(44.4268, 26.1025);
    private static readonly Point B = new(45.6427, 25.5887);
    private static readonly Point C = new(44.9419, 26.0225);

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RoutingUsesCacheAndFailsSoftly()
    {
        string[] keys = [A.Key, B.Key, C.Key];
        foreach (var (from, i) in keys.Select((k, i) => (k, i)))
        {
            foreach (var (to, j) in keys.Select((k, j) => (k, j)).Where(t => t.j != i))
            {
                await database.ExecuteAsync(
                    "INSERT INTO road_distances (from_key, to_key, km, minutes) VALUES (@from, @to, @km, @minutes)",
                    new { from, to, km = 100 + i * 10 + j, minutes = 60 + i + j });
            }
        }
        var coords = string.Create(CultureInfo.InvariantCulture, $"{A.Lng:F5},{A.Lat:F5};{B.Lng:F5},{B.Lat:F5}");
        await database.ExecuteAsync(
            "INSERT INTO road_routes (route_key, km, minutes, geometry, created_at) VALUES (@key, 171.5, 160, '[[44.4268,26.1025],[45.6427,25.5887]]', '2026-11-18 10:00:00')",
            new { key = OsrmRoads.RouteKey(coords) });

        var routing = new OsrmRoads(new Uri("http://osrm.test"), new FakeHttp(), new DbRoadCache(database.Database), TestClock.At(new DateTime(2026, 11, 18, 10, 0, 0)));

        Snapshot.Matches("rutare", new JsonObject
        {
            ["keys"] = new JsonArray([.. keys.Select(k => (JsonNode?)k)]),
            ["cachedMatrix"] = (await routing.MatrixAsync([A, B, C]))?.ToJson(),
            ["onePoint"] = (await routing.MatrixAsync([A, A]))?.ToJson(),
            ["missingMatrix"] = (await routing.MatrixAsync([A, new Point(46.77, 23.62)]))?.ToJson(),
            ["cachedRoute"] = (await routing.RouteAsync([A, B]))?.ToJson(),
            ["missingRoute"] = (await routing.RouteAsync([A, C]))?.ToJson(),
            ["simplify"] = new JsonArray([
                .. Geometry.Simplify([new(44.0, 26.0), new(44.00001, 26.5), new(44.0, 27.0), new(44.5, 27.5), new(44.0, 26.0)])
                    .Select(p => (JsonNode?)new JsonArray(p.Lat, p.Lng)),
            ]),
        });
    }
}
