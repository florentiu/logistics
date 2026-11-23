using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.Geo;
using Logistics.Domain.Planning.Routing;
using Logistics.Infrastructure.Routing;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Snapshots;

/// <summary>
/// Rutarea (cache-ul de distanțe și drumuri), față de instantaneul rutare. Serverul de rutare
/// nu răspunde în teste. Cache-ul e aici în memorie; cu baza, e testul cu același nume din
/// Logistics.Web.Tests, cu același instantaneu.
/// </summary>
public sealed class RoutingSnapshotTest
{
    private static readonly Point A = new(44.4268, 26.1025);
    private static readonly Point B = new(45.6427, 25.5887);
    private static readonly Point C = new(44.9419, 26.0225);

    [Fact]
    public async Task RoutingUsesCacheAndFailsSoftly()
    {
        string[] keys = [A.Key, B.Key, C.Key];
        var cache = new InMemoryRoadCache();
        await cache.SaveDistancesAsync(keys, [
            .. from i in Enumerable.Range(0, 3)
               from j in Enumerable.Range(0, 3)
               where i != j
               select new RoadDistance(keys[i], keys[j], 100 + i * 10 + j, 60 + i + j),
        ]);
        var coords = string.Create(CultureInfo.InvariantCulture, $"{A.Lng:F5},{A.Lat:F5};{B.Lng:F5},{B.Lat:F5}");
        await cache.SaveRouteAsync(OsrmRoads.RouteKey(coords), new RoadRoute([A, B], 171.5, 160), DateTimeOffset.UnixEpoch);

        var routing = new OsrmRoads(new Uri("http://osrm.test"), new FakeHttp(), cache, TestClock.At(new DateTime(2026, 11, 18, 10, 0, 0)));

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
