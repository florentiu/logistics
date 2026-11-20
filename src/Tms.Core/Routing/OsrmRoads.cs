using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Tms.Geo;
using Tms.Shared;

namespace Tms.Routing;

/// <summary>
/// Distanțe și drumuri reale, de la serverul nostru de rutare (OSRM local:
/// <c>npm run routing:setup</c>, apoi <c>docker compose up -d osrm</c>).
/// </summary>
/// <remarks>
/// Adresa serverului vine din configurarea aplicației. Rezultatele se păstrează în
/// <see cref="IRoadCache"/>. Dacă serverul nu răspunde, metodele întorc null, iar
/// planificarea folosește estimări.
/// </remarks>
public sealed class OsrmRoads(Uri server, IHttpTransport http, IRoadCache cache, TimeProvider clock) : IRoadNetwork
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
        var data = await GetAsync($"/table/v1/driving/{coords}?annotations=distance,duration", cancellationToken).ConfigureAwait(false);
        if (data?["code"].ReadString() != "Ok")
        {
            return null;
        }

        var batch = new List<RoadDistance>();
        for (var i = 0; i < keys.Count; i++)
        {
            for (var j = 0; j < keys.Count; j++)
            {
                var meters = Cell(data["distances"], i, j);
                var seconds = Cell(data["durations"], i, j);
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

        var data = await GetAsync($"/route/v1/driving/{coords}?overview=full&geometries=geojson", cancellationToken).ConfigureAwait(false);
        if (data?["code"].ReadString() != "Ok" || data["routes"] is not JsonArray { Count: > 0 } routes)
        {
            return null;
        }

        var route = routes[0];
        var geometry = route?["geometry"]?["coordinates"] as JsonArray ?? [];
        var value = new RoadRoute(
            Coords: Geometry.Simplify([.. geometry.OfType<JsonArray>()
                .Where(c => c.Count >= 2)
                .Select(c => new Point(Rounding.Round(c[1].ReadDouble(), 5), Rounding.Round(c[0].ReadDouble(), 5)))]),
            Km: Rounding.Round(route?["distance"].ReadDouble() / 1000 ?? 0, 1),
            Minutes: Rounding.Round(route?["duration"].ReadDouble() / 60 ?? 0));
        await cache.SaveRouteAsync(hash, value, clock.GetLocalNow(), cancellationToken).ConfigureAwait(false);

        return value;
    }

    /// <summary>Cheia unui drum în cache: SHA-1 pe coordonatele cerute, ca în PHP (cheile deja salvate rămân bune).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA5350",
        Justification = "SHA-1 e doar cheia unui cache, nu o semnătură; trebuie să rămână aceeași cu cea din PHP.")]
    public static string RouteKey(string coords) => Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(coords)));

    private static double? Cell(JsonNode? table, int i, int j) =>
        table is JsonArray rows && i < rows.Count && rows[i] is JsonArray row && j < row.Count && row[j].IsNumber
            ? row[j].ReadDouble()
            : null;

    private async Task<JsonNode?> GetAsync(string path, CancellationToken cancellationToken)
    {
        var response = await http.SendAsync("GET", new Uri(baseUrl + path), cancellationToken: cancellationToken).ConfigureAwait(false);

        return response.Status == 200 ? response.Json() : null;
    }
}
