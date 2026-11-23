namespace Logistics.Domain.Planning.Routing;

/// <summary>Distanțele și drumurile deja aflate de la serverul de rutare.</summary>
public interface IRoadCache
{
    /// <summary>Distanțele păstrate între punctele date (după cheie), în ordinea cheilor (de la, apoi până la).</summary>
    Task<IReadOnlyList<RoadDistance>> DistancesAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default);

    /// <summary>Înlocuiește distanțele dintre punctele date, într-o singură tranzacție.</summary>
    Task SaveDistancesAsync(IReadOnlyList<string> keys, IReadOnlyList<RoadDistance> rows, CancellationToken cancellationToken = default);

    Task<RoadRoute?> RouteAsync(string hash, CancellationToken cancellationToken = default);

    Task SaveRouteAsync(string hash, RoadRoute route, DateTimeOffset createdAt, CancellationToken cancellationToken = default);
}
