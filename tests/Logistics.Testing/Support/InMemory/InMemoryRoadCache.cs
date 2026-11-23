using Logistics.Domain.Planning.Routing;

namespace Logistics.Tests.Support.InMemory;

/// <summary>Cache-ul de rutare în memorie, cu distanțele date în ordinea cheilor, ca din bază.</summary>
public sealed class InMemoryRoadCache : IRoadCache
{
    private readonly List<RoadDistance> distances = [];
    private readonly Dictionary<string, RoadRoute> routes = [];

    public IReadOnlyDictionary<string, RoadRoute> Routes => routes;

    public Task<IReadOnlyList<RoadDistance>> DistancesAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<RoadDistance> found =
        [
            .. distances
                .Where(d => keys.Contains(d.FromKey) && keys.Contains(d.ToKey))
                .OrderBy(d => d.FromKey, StringComparer.Ordinal)
                .ThenBy(d => d.ToKey, StringComparer.Ordinal),
        ];

        return Task.FromResult(found);
    }

    public Task SaveDistancesAsync(IReadOnlyList<string> keys, IReadOnlyList<RoadDistance> rows, CancellationToken cancellationToken = default)
    {
        distances.RemoveAll(d => keys.Contains(d.FromKey) && keys.Contains(d.ToKey));
        distances.AddRange(rows);

        return Task.CompletedTask;
    }

    public Task<RoadRoute?> RouteAsync(string hash, CancellationToken cancellationToken = default) =>
        Task.FromResult(routes.GetValueOrDefault(hash));

    public Task SaveRouteAsync(string hash, RoadRoute route, DateTimeOffset createdAt, CancellationToken cancellationToken = default)
    {
        routes[hash] = route;

        return Task.CompletedTask;
    }
}
