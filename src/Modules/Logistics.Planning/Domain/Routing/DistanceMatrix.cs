using Logistics.Kernel.Geo;

namespace Logistics.Planning.Domain.Routing;

/// <summary>
/// Distanțele pe drum între puncte: reale (din <see cref="IRoadNetwork.MatrixAsync"/>), iar
/// unde lipsesc, estimate: linie dreaptă × 1,2, cu 65 km/h.
/// </summary>
public sealed class DistanceMatrix(RoadMatrix? matrix = null)
{
    private const double RoadFactor = 1.2;   // drumul e cam cu 20% mai lung decât linia dreaptă
    private const double EstimatedKmh = 65;  // viteza medie estimată

    /// <summary>Avem distanțe de la serverul de rutare (nu doar estimări).</summary>
    public bool IsReal => matrix is not null;

    public double Km(Point from, Point to)
    {
        var (a, b) = (from.Key, to.Key);

        return a == b ? 0.0 : matrix?.Km(a, b) ?? EstimateKm(from, to);
    }

    public double Minutes(Point from, Point to)
    {
        var (a, b) = (from.Key, to.Key);

        return a == b ? 0.0 : matrix?.Minutes(a, b) ?? EstimateKm(from, to) / EstimatedKmh * 60;
    }

    /// <summary>Drumul depozit → opriri, în ordine → depozit (0 fără opriri).</summary>
    public double RoundTripKm(Point depot, IReadOnlyList<Point> stops) => RoundTrip(depot, stops, Km);

    public double RoundTripMinutes(Point depot, IReadOnlyList<Point> stops) => RoundTrip(depot, stops, Minutes);

    /// <summary>Linie dreaptă (haversine) × 1,2.</summary>
    public static double EstimateKm(Point from, Point to)
    {
        const double rad = Math.PI / 180;
        var dLat = (to.Lat - from.Lat) * rad;
        var dLng = (to.Lng - from.Lng) * rad;
        var h = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(from.Lat * rad) * Math.Cos(to.Lat * rad) * Math.Pow(Math.Sin(dLng / 2), 2);

        return 2 * 6371 * Math.Asin(Math.Sqrt(h)) * RoadFactor;
    }

    private static double RoundTrip(Point depot, IReadOnlyList<Point> stops, Func<Point, Point, double> leg)
    {
        if (stops.Count == 0)
        {
            return 0.0;
        }
        var total = 0.0;
        var here = depot;
        foreach (var stop in stops)
        {
            total += leg(here, stop);
            here = stop;
        }

        return total + leg(here, depot);
    }
}
