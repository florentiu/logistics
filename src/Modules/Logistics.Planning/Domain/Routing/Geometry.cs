using Logistics.Kernel.Geo;

namespace Logistics.Planning.Domain.Routing;

/// <summary>Calcule pe puncte și drumuri, fără server de rutare.</summary>
public static class Geometry
{
    /// <summary>Mai puține puncte pe drum, aceeași formă (Douglas-Peucker, toleranță ~10 m).</summary>
    public static IReadOnlyList<Point> Simplify(IReadOnlyList<Point> points, double tolerance = 0.0001)
    {
        var count = points.Count;
        if (count < 3)
        {
            return points;
        }

        var keep = new bool[count];
        keep[0] = keep[count - 1] = true;
        var stack = new Stack<(int First, int Last)>();
        stack.Push((0, count - 1));

        while (stack.Count > 0)
        {
            var (first, last) = stack.Pop();
            var (ay, ax) = (points[first].Lat, points[first].Lng);
            var (by, bx) = (points[last].Lat, points[last].Lng);
            var dx = bx - ax;
            var dy = by - ay;
            var length = Math.Sqrt(dx * dx + dy * dy);

            int? index = null;
            var max = tolerance;
            for (var i = first + 1; i < last; i++)
            {
                var (py, px) = (points[i].Lat, points[i].Lng);
                // capetele în același loc (cursă dus-întors): distanța până la acel punct
                var distance = length < 1e-9
                    ? Math.Sqrt(Math.Pow(px - ax, 2) + Math.Pow(py - ay, 2))
                    : Math.Abs(dy * px - dx * py + bx * ay - by * ax) / length;
                if (distance > max)
                {
                    max = distance;
                    index = i;
                }
            }
            if (index is int kept)
            {
                keep[kept] = true;
                stack.Push((first, kept));
                stack.Push((kept, last));
            }
        }

        return [.. points.Where((_, i) => keep[i])];
    }
}
