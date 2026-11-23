using Logistics.Domain.Geo;

namespace Logistics.Domain.Planning.Routing;

/// <summary>Distanțe și drumuri reale. Dacă nu sunt disponibile, metodele întorc null.</summary>
public interface IRoadNetwork
{
    /// <summary>Distanțele (km) și duratele (minute) între toate punctele.</summary>
    Task<RoadMatrix?> MatrixAsync(IReadOnlyList<Point> points, CancellationToken cancellationToken = default);

    /// <summary>Drumul printre puncte, în ordine.</summary>
    Task<RoadRoute?> RouteAsync(IReadOnlyList<Point> points, CancellationToken cancellationToken = default);
}
