using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Logistics.Domain.Geo;
using Logistics.Domain.Planning.Routing;
using Logistics.Infrastructure.Http;

namespace Logistics.Infrastructure.Routing;

/// <summary>
/// Distanțe și drumuri reale, de la serverul nostru de rutare (OSRM local:
/// <c>npm run routing:setup</c>, apoi <c>docker compose up -d osrm</c>).
/// </summary>
/// <remarks>
/// Adresa serverului vine din configurarea aplicației. Rezultatele se păstrează în
/// <see cref="IRoadCache"/>. Dacă serverul nu răspunde, metodele întorc null, iar
/// planificarea folosește estimări.
/// </remarks>
internal sealed class OsrmRoads(Uri server, IHttpTransport http, IRoadCache cache, TimeProvider clock) : IRoadNetwork
{
    private readonly string baseUrl = server.AbsoluteUri.TrimEnd('/');

    public async Task<RoadMatrix?> MatrixAsync(IReadOnlyList<Point> points, CancellationToken cancellationToken = default)
    {
        var keys = points.Select(p => p.Key).Distinct().ToList();
        var result = new RoadMatrix();
        if (keys.Count < 2)
        {
            return result;
        }

        var rows = await cache.DistancesAsync(keys, cancellationToken).ConfigureAwait(false);
        foreach (var row in rows)
        {
            result.Set(row.FromKey, row.ToKey, row.Km, row.Minutes);
        }
        if (rows.Count >= keys.Count * (keys.Count - 1))
        {
            return result;
        }

        // Lipsește ceva: cerem toată matricea (pentru câteva sute de puncte durează milisecunde)
        var coords = string.Join(';', keys.Select(key => key.Split(',') is [var lat, var lng] ? $"{lng},{lat}" : key));
        var data = await GetAsync<TableAnswer>($"/table/v1/driving/{coords}?annotations=distance,duration", cancellationToken).ConfigureAwait(false);
        if (data is not { Code: "Ok" })
        {
            return null;
        }

        var batch = new List<RoadDistance>();
        for (var i = 0; i < keys.Count; i++)
        {
            for (var j = 0; j < keys.Count; j++)
            {
                var meters = Cell(data.Distances, i, j);
                var seconds = Cell(data.Durations, i, j);
                if (i == j || meters is null || seconds is null)
                {
                    continue;
                }
                result.Set(keys[i], keys[j], meters.Value / 1000, seconds.Value / 60);
                batch.Add(new RoadDistance(keys[i], keys[j], meters.Value / 1000, seconds.Value / 60));
            }
        }

        await cache.SaveDistancesAsync(keys, batch, cancellationToken).ConfigureAwait(false);

        return result;
    }

    public async Task<RoadRoute?> RouteAsync(IReadOnlyList<Point> points, CancellationToken cancellationToken = default)
    {
        var coords = string.Join(';', points.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Lng:F5},{p.Lat:F5}")));
        var hash = RouteKey(coords);

        var cached = await cache.RouteAsync(hash, cancellationToken).ConfigureAwait(false);
        if (cached is not null)
        {
            return cached;
        }

        var data = await GetAsync<RouteAnswer>($"/route/v1/driving/{coords}?overview=full&geometries=geojson", cancellationToken).ConfigureAwait(false);
        if (data is not { Code: "Ok", Routes: [var route, ..] })
        {
            return null;
        }

        // GeoJSON: [lng, lat]
        var value = new RoadRoute(
            Coords: Geometry.Simplify([.. (route.Geometry?.Coordinates ?? [])
                .Where(c => c.Count >= 2)
                .Select(c => new Point(Math.Round(c[1], 5, MidpointRounding.AwayFromZero), Math.Round(c[0], 5, MidpointRounding.AwayFromZero)))]),
            Km: Math.Round(route.Distance / 1000, 1, MidpointRounding.AwayFromZero),
            Minutes: Math.Round(route.Duration / 60, MidpointRounding.AwayFromZero));
        await cache.SaveRouteAsync(hash, value, clock.GetLocalNow(), cancellationToken).ConfigureAwait(false);

        return value;
    }

    /// <summary>Cheia unui drum în cache: SHA-256 pe coordonatele cerute.</summary>
    public static string RouteKey(string coords) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(coords)));

    private static double? Cell(IReadOnlyList<IReadOnlyList<double?>>? table, int i, int j) =>
        table is not null && i < table.Count && j < table[i].Count ? table[i][j] : null;

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken)
        where T : class
    {
        var response = await http.SendAsync("GET", new Uri(baseUrl + path), cancellationToken: cancellationToken).ConfigureAwait(false);

        return response.Status == 200 ? response.Read<T>() : null;
    }

    /// <summary>Răspunsul lui /table: metri și secunde între fiecare două puncte (null: fără drum).</summary>
    private sealed record TableAnswer(string? Code, IReadOnlyList<IReadOnlyList<double?>>? Distances, IReadOnlyList<IReadOnlyList<double?>>? Durations);

    /// <summary>Răspunsul lui /route: drumurile găsite, primul e cel bun.</summary>
    private sealed record RouteAnswer(string? Code, IReadOnlyList<RouteFound>? Routes);

    private sealed record RouteFound(double Distance, double Duration, RouteGeometry? Geometry);

    private sealed record RouteGeometry(IReadOnlyList<IReadOnlyList<double>>? Coordinates);
}
