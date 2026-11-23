using Logistics.Kernel.Geo;

namespace Logistics.Planning.Domain.Routing;

/// <summary>Fără server de rutare: planificarea folosește estimări (linie dreaptă × 1,2).</summary>
public sealed class EstimatedRoads : IRoadNetwork
{
    public Task<RoadMatrix?> MatrixAsync(IReadOnlyList<Point> points, CancellationToken cancellationToken = default) =>
        Task.FromResult<RoadMatrix?>(null);

    public Task<RoadRoute?> RouteAsync(IReadOnlyList<Point> points, CancellationToken cancellationToken = default) =>
        Task.FromResult<RoadRoute?>(null);
}
