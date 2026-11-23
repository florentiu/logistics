using Logistics.Domain.Planning.Routing;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Planning;

/// <summary>Distanțele (road_distances) și drumurile (road_routes) aflate de la serverul de rutare.</summary>
internal sealed class DbRoadCache(LogisticsDbContext context) : IRoadCache
{
    /// <summary>Blocarea scrierii distanțelor (<see cref="LogisticsDbContext.HoldAsync"/>).</summary>
    private const string Lock = "road_distances";

    public async Task<IReadOnlyList<RoadDistance>> DistancesAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default)
    {
        var points = keys.ToList();
        var rows = await context.RoadDistances
            .Where(distance => points.Contains(distance.FromKey) && points.Contains(distance.ToKey))
            .OrderBy(distance => distance.FromKey)
            .ThenBy(distance => distance.ToKey)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return [.. rows.Select(row => row.ToDistance())];
    }

    public Task SaveDistancesAsync(IReadOnlyList<string> keys, IReadOnlyList<RoadDistance> rows, CancellationToken cancellationToken = default)
    {
        var points = keys.ToList();

        return context.WriteAsync(
            async () =>
            {
                // două matrici cu puncte comune se înlocuiesc pe rând, inclusiv la prima scriere
                await context.HoldAsync([Lock], cancellationToken).ConfigureAwait(false);
                await context.RoadDistances
                    .Where(distance => points.Contains(distance.FromKey) && points.Contains(distance.ToKey))
                    .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                context.RoadDistances.AddRange(rows.Select(RoadDistanceRow.From));
            },
            cancellationToken);
    }

    public async Task<RoadRoute?> RouteAsync(string hash, CancellationToken cancellationToken = default) =>
        (await context.RoadRoutes.FirstOrDefaultAsync(route => route.RouteKey == hash, cancellationToken).ConfigureAwait(false))?.ToRoute();

    public Task SaveRouteAsync(string hash, RoadRoute route, DateTimeOffset createdAt, CancellationToken cancellationToken = default) =>
        context.AddOrUpdateAsync(RoadRouteRow.From(hash, route, createdAt), cancellationToken);
}
