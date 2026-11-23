using Logistics.Domain.Fleet;
using Logistics.Domain.Geo;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning.Routing;

namespace Logistics.Domain.Planning;

/// <summary>
/// Cursa unei mașini, în timp ce se planifică: opririle în ordine, volumul încărcat și
/// lungimea drumului (depozit → opriri → depozit).
/// </summary>
public sealed class Route(Vehicle vehicle, Point depot, DistanceMatrix distances)
{
    /// <summary>O mașină nu se umple niciodată 100% din volum.</summary>
    private const double UsableVolume = 0.85;

    private List<Assignment> stops = [];

    public Vehicle Vehicle { get; } = vehicle;

    public bool IsEmpty => stops.Count == 0;

    public IReadOnlyList<Assignment> Stops => stops;

    public double Km { get; private set; }

    public double Minutes => distances.RoundTripMinutes(depot, Points(stops));

    public double M3 { get; private set; }

    public double CapacityM3 => Vehicle.CapacityM3;

    public bool IsOverloaded => M3 > UsableM3;

    /// <summary>Încape după volum (coletele sunt ușoare; greutatea nu contează).</summary>
    public bool Fits(Order order) => M3 + order.M3 <= UsableM3;

    /// <summary>Locul din cursă unde comanda lungește cel mai puțin drumul.</summary>
    public Insertion InsertionOf(Order order)
    {
        var points = Points(stops);
        var last = points.Count;
        var best = new Insertion(double.PositiveInfinity, 0);

        for (var p = 0; p <= last; p++)
        {
            var before = p == 0 ? depot : points[p - 1];
            var after = p == last ? depot : points[p];
            var extra = distances.Km(before, order.Point) + distances.Km(order.Point, after) - distances.Km(before, after);
            if (extra < best.ExtraKm)
            {
                best = new Insertion(extra, p);
            }
        }

        return best;
    }

    public void Insert(Assignment order, Insertion at)
    {
        stops.Insert(at.Position, order);
        M3 += order.Order.M3;
        Km = LengthOf(stops);
        order.AssignTo(Vehicle.Id);
    }

    /// <summary>Scurtează drumul (2-opt): inversează bucăți din ordinea opririlor cât timp drumul scade.</summary>
    public void Optimize()
    {
        var current = stops;
        var n = current.Count;
        var improved = n > 2;

        while (improved)
        {
            improved = false;
            var length = LengthOf(current);
            for (var i = 0; i < n - 1; i++)
            {
                for (var k = i + 1; k < n; k++)
                {
                    List<Assignment> candidate = [.. current[..i], .. Enumerable.Reverse(current[i..(k + 1)]), .. current[(k + 1)..]];
                    var km = LengthOf(candidate);
                    if (km < length - 0.01)
                    {
                        current = candidate;
                        length = km;
                        improved = true;
                    }
                }
            }
        }

        stops = current;
        Km = LengthOf(stops);
    }

    /// <summary>Oprirea cea mai îndepărtată de depozit: capătul cursei.</summary>
    public Assignment? Destination()
    {
        Assignment? end = null;
        foreach (var stop in stops)
        {
            if (end is null || stop.Km > end.Km)
            {
                end = stop;
            }
        }

        return end;
    }

    private double UsableM3 => CapacityM3 * UsableVolume;

    private double LengthOf(List<Assignment> route) => distances.RoundTripKm(depot, Points(route));

    private static List<Point> Points(List<Assignment> route) => [.. route.Select(stop => stop.Order.Point)];
}
