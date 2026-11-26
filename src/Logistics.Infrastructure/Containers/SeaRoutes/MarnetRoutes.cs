using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text.Json;
using Logistics.Domain.Containers;
using Logistics.Domain.Geo;

namespace Logistics.Infrastructure.Containers.SeaRoutes;

/// <summary>
/// Drumurile pe mare din rețeaua maritimă Eurostat (SeaRoute / MARNET, licență EUPL-1.2, în
/// <c>MARNET-LICENSE.txt</c>): un graf de ~56.000 de puncte pe mare și ~106.000 de segmente (în mile
/// marine, fiecare dat o dată, parcurs în ambele sensuri), cu strâmtorile și canalele. Fiecare port se leagă de cel mai apropiat punct al
/// rețelei, iar drumul e cel mai scurt (Dijkstra). Datele le pune <c>scripts/sea-routes.sh</c>.
/// </summary>
/// <remarks>
/// Rețeaua se citește o dată, la primul drum cerut; drumul dintre două puncte ale rețelei se
/// păstrează cât merge aplicația (perechile de porturi sunt puține). Longitudinile drumului sunt
/// continue (179 → 181, nu → -179), ca linia să nu traverseze harta peste antimeridian.
/// </remarks>
internal sealed class MarnetRoutes : ISeaRoutes
{
    private readonly Lazy<Network> network = new(Network.Load, LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly ConcurrentDictionary<(int From, int To), int[]> paths = new();

    public IReadOnlyList<Point> Between(Point from, Point to)
    {
        var net = network.Value;
        var path = paths.GetOrAdd((net.Nearest(from), net.Nearest(to)), pair => net.Shortest(pair.From, pair.To));
        List<Point> line = [from, .. path.Select(node => net.Points[node]), to];

        return Continuous(line);
    }

    private static List<Point> Continuous(List<Point> line)
    {
        for (var i = 1; i < line.Count; i++)
        {
            var lng = line[i].Lng;
            while (lng - line[i - 1].Lng > 180)
            {
                lng -= 360;
            }
            while (lng - line[i - 1].Lng < -180)
            {
                lng += 360;
            }
            line[i] = line[i] with { Lng = lng };
        }

        return line;
    }

    /// <summary>Rețeaua: punctele (după index) și muchiile fiecăruia, una după alta (<see cref="Start"/>).</summary>
    private sealed class Network(Point[] points, int[] start, int[] targets, double[] miles)
    {
        public Point[] Points => points;

        public int[] Start => start;

        public static Network Load()
        {
            using var nodes = Read("marnet-nodes.json.gz");
            using var edges = Read("marnet-edges.json.gz");
            var ids = new Dictionary<int, int>();
            List<Point> points = [];
            foreach (var node in nodes.RootElement.EnumerateArray())
            {
                ids[node[0].GetInt32()] = points.Count;
                points.Add(new Point(node[2].GetDouble(), node[1].GetDouble()));
            }

            // fiecare segment al rețelei e dat o dată, într-un singur sens: navele merg pe el în amândouă
            var links = edges.RootElement.EnumerateArray()
                .Select(edge => (From: ids[edge[0].GetInt32()], To: ids[edge[1].GetInt32()], Miles: edge[2].GetDouble()))
                .SelectMany(edge => new[] { edge, (From: edge.To, To: edge.From, edge.Miles) })
                .Distinct()
                .OrderBy(edge => edge.From)
                .ToList();
            var start = new int[points.Count + 1];
            foreach (var link in links)
            {
                start[link.From + 1]++;
            }
            for (var i = 0; i < points.Count; i++)
            {
                start[i + 1] += start[i];
            }

            return new Network([.. points], start, [.. links.Select(l => l.To)], [.. links.Select(l => l.Miles)]);
        }

        /// <summary>Punctul rețelei cel mai apropiat (pe hartă, cu longitudinea scurtată spre poli).</summary>
        public int Nearest(Point point)
        {
            var best = 0;
            var closest = double.MaxValue;
            var shrink = Math.Cos(point.Lat * Math.PI / 180);
            for (var i = 0; i < points.Length; i++)
            {
                var dLng = Math.Abs(points[i].Lng - point.Lng);
                dLng = Math.Min(dLng, 360 - dLng) * shrink;
                var dLat = points[i].Lat - point.Lat;
                var distance = (dLat * dLat) + (dLng * dLng);
                if (distance < closest)
                {
                    (best, closest) = (i, distance);
                }
            }

            return best;
        }

        /// <summary>Punctele celui mai scurt drum, de la <paramref name="from"/> la <paramref name="to"/>; gol dacă nu se leagă.</summary>
        public int[] Shortest(int from, int to)
        {
            var distance = new double[points.Length];
            var previous = new int[points.Length];
            Array.Fill(distance, double.PositiveInfinity);
            Array.Fill(previous, -1);
            distance[from] = 0;
            var queue = new PriorityQueue<int, double>();
            queue.Enqueue(from, 0);
            while (queue.TryDequeue(out var node, out var reached))
            {
                if (node == to)
                {
                    break;
                }
                if (reached > distance[node])
                {
                    continue; // o intrare veche: s-a găsit între timp un drum mai scurt
                }
                for (var e = start[node]; e < start[node + 1]; e++)
                {
                    var next = targets[e];
                    var through = reached + miles[e];
                    if (through < distance[next])
                    {
                        distance[next] = through;
                        previous[next] = node;
                        queue.Enqueue(next, through);
                    }
                }
            }
            if (double.IsPositiveInfinity(distance[to]))
            {
                return [];
            }

            List<int> path = [];
            for (var node = to; node != -1; node = previous[node])
            {
                path.Add(node);
            }
            path.Reverse();

            return [.. path];
        }

        private static JsonDocument Read(string name)
        {
            using var stream = typeof(MarnetRoutes).Assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Lipsește resursa {name} (scripts/sea-routes.sh).");
            using var unzipped = new GZipStream(stream, CompressionMode.Decompress);

            return JsonDocument.Parse(unzipped);
        }
    }
}
