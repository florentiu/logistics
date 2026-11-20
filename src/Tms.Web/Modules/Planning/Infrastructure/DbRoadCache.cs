using System.Text.Json;
using System.Text.Json.Nodes;
using Tms.Geo;
using Tms.Routing;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Planning.Infrastructure;

/// <summary>Distanțele (road_distances) și drumurile (road_routes) aflate de la serverul de rutare.</summary>
public sealed class DbRoadCache(Database database) : IRoadCache
{
    public async Task<IReadOnlyList<RoadDistance>> DistancesAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            "SELECT * FROM road_distances WHERE from_key = ANY(@keys) AND to_key = ANY(@keys) ORDER BY from_key, to_key",
            new { keys = keys.ToArray() }).ConfigureAwait(false);

        return [.. rows.Select(row => new RoadDistance(row.GetString("from_key"), row.GetString("to_key"), row.GetDouble("km"), row.GetDouble("minutes")))];
    }

    public async Task SaveDistancesAsync(IReadOnlyList<string> keys, IReadOnlyList<RoadDistance> rows, CancellationToken cancellationToken = default)
    {
        await using var db = await database.BeginAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "DELETE FROM road_distances WHERE from_key = ANY(@keys) AND to_key = ANY(@keys)",
            new { keys = keys.ToArray() }).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO road_distances (from_key, to_key, km, minutes) SELECT * FROM unnest(@from, @to, @km, @minutes)",
            new
            {
                from = rows.Select(r => r.FromKey).ToArray(),
                to = rows.Select(r => r.ToKey).ToArray(),
                km = rows.Select(r => r.Km).ToArray(),
                minutes = rows.Select(r => r.Minutes).ToArray(),
            }).ConfigureAwait(false);
        await db.CommitAsync().ConfigureAwait(false);
    }

    public async Task<RoadRoute?> RouteAsync(string hash, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.RowAsync("SELECT km, minutes, geometry FROM road_routes WHERE route_key = @hash", new { hash }).ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        // geometria: [[lat, lng], ...]
        var coords = row.GetJsonOrNull("geometry") is { ValueKind: JsonValueKind.Array } points
            ? points.EnumerateArray().Select(p => new Point(p[0].GetDouble(), p[1].GetDouble())).ToList()
            : [];

        return new RoadRoute(coords, row.GetDouble("km"), row.GetDouble("minutes"));
    }

    public async Task SaveRouteAsync(string hash, RoadRoute route, DateTimeOffset createdAt, CancellationToken cancellationToken = default)
    {
        var geometry = new JsonArray([.. route.Coords.Select(p => (JsonNode?)new JsonArray(p.Lat, p.Lng))]);
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            INSERT INTO road_routes (route_key, km, minutes, geometry, created_at) VALUES (@hash, @km, @minutes, @geometry, @createdAt)
            ON CONFLICT (route_key) DO UPDATE SET km = EXCLUDED.km, minutes = EXCLUDED.minutes, geometry = EXCLUDED.geometry, created_at = EXCLUDED.created_at
            """,
            new { hash, km = route.Km, minutes = route.Minutes, geometry = geometry.ToJsonString(), createdAt = DbValues.Local(createdAt) }).ConfigureAwait(false);
    }
}
