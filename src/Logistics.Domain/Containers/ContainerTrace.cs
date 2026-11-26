using Logistics.Domain.Geo;

namespace Logistics.Domain.Containers;

/// <summary>
/// Ce se desenează pe hartă pentru un container: porturile drumului (cele cu loc pe hartă, plus
/// destinația), drumul parcurs și cel rămas, pe mare, și unde e acum. În port, e portul. Pe mare,
/// locul e estimat: pe drumul dintre portul din care a plecat și următorul, cât s-a scurs din
/// timpul dintre plecare și sosirea așteptată acolo (<see cref="AtSea"/>).
/// </summary>
/// <remarks>Se calculează doar din forma aplicației (drumul, porturile), deci la fel oricare a fost sursa.</remarks>
public sealed record ContainerTrace(IReadOnlyList<Port> Places, IReadOnlyList<Point> Traveled, IReadOnlyList<Point> Remaining, Point? Position, bool AtSea)
{
    private const double EarthKm = 6371;

    public static ContainerTrace None { get; } = new([], [], [], null, false);

    public static ContainerTrace Of(TrackedContainer container, ContainerJourney journey, ISeaRoutes routes, DateTimeOffset now)
    {
        // porturile cu loc pe hartă, în ordine; destinația la urmă, dacă evenimentele nu ajung la ea
        List<ContainerStop> places = [.. journey.Stops.Where(stop => stop.Port?.Location is not null)];
        if (container.Destination?.Location is not null && (places.Count == 0 || !places[^1].Port!.IsSameAs(container.Destination)))
        {
            places.Add(new ContainerStop(container.Destination, []));
        }
        if (places.Count == 0)
        {
            return None;
        }
        var ports = places.Select(stop => stop.Port!).ToList();
        var legs = Enumerable.Range(0, places.Count - 1).Select(i => routes.Between(ports[i].Location!, ports[i + 1].Location!)).ToList();

        // ultimul port în care s-a întâmplat ceva efectiv; niciunul: e încă în primul
        var here = places.FindLastIndex(stop => stop.Events.Any(Happened));
        if (here < 0)
        {
            return new ContainerTrace(ports, [], Join(legs), ports[0].Location, false);
        }
        var last = places[here].Events.Last(Happened);
        if (last.Kind != ContainerEventKind.Departed || here == places.Count - 1)
        {
            return new ContainerTrace(ports, Join(legs.Take(here)), Join(legs.Skip(here)), ports[here].Location, false);
        }

        // pe mare: cât din drumul până la următorul port, după cât din timp a trecut
        var next = places[here + 1];
        var arrival = next.Events.FirstOrDefault(e => e.Kind == ContainerEventKind.Arrived)?.At
            ?? (next.Events.Count > 0 ? next.Events[0].At : (DateTimeOffset?)null)
            ?? (next.Port!.IsSameAs(container.Destination) ? container.Eta : null);
        var share = arrival is { } at && at > last.At ? Math.Clamp((now - last.At) / (at - last.At), 0, 1) : 0;
        var (before, position, after) = Split(legs[here], share);

        return new ContainerTrace(ports, Join([.. legs.Take(here), before]), Join([after, .. legs.Skip(here + 1)]), position, true);
    }

    private static bool Happened(ContainerEvent item) => item.Actual && item.Kind != ContainerEventKind.Other;

    // drumurile la rând, fără punctul comun de două ori
    private static List<Point> Join(IEnumerable<IReadOnlyList<Point>> legs)
    {
        List<Point> line = [];
        foreach (var point in legs.SelectMany(leg => leg))
        {
            if (line.Count == 0 || line[^1] != point)
            {
                line.Add(point);
            }
        }

        return line;
    }

    /// <summary>Punctul aflat la <paramref name="share"/> din lungimea drumului, cu drumul de dinainte și de după el.</summary>
    private static (List<Point> Before, Point At, List<Point> After) Split(IReadOnlyList<Point> line, double share)
    {
        var lengths = line.Zip(line.Skip(1), Km).ToList();
        var target = lengths.Sum() * share;
        for (var i = 0; i < lengths.Count; i++)
        {
            if (target <= lengths[i])
            {
                var part = lengths[i] == 0 ? 0 : target / lengths[i];
                var at = new Point(line[i].Lat + ((line[i + 1].Lat - line[i].Lat) * part), line[i].Lng + ((line[i + 1].Lng - line[i].Lng) * part));

                return ([.. line.Take(i + 1), at], at, [at, .. line.Skip(i + 1)]);
            }
            target -= lengths[i];
        }

        return ([.. line], line[^1], [line[^1]]);
    }

    // distanța pe sferă (haversine)
    private static double Km(Point a, Point b)
    {
        var dLat = Radians(b.Lat - a.Lat);
        var dLng = Radians(b.Lng - a.Lng);
        var h = (Math.Sin(dLat / 2) * Math.Sin(dLat / 2)) + (Math.Cos(Radians(a.Lat)) * Math.Cos(Radians(b.Lat)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2));

        return 2 * EarthKm * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    private static double Radians(double degrees) => degrees * Math.PI / 180;
}
