using System.Text.Json.Nodes;

namespace Logistics.Planning.Domain.Routing;

/// <summary>
/// Distanțele (km) și duratele (minute) de la serverul de rutare, între punctele cerute,
/// după cheia lor (<see cref="Kernel.Geo.Point.Key"/>). Ce lipsește, <see cref="DistanceMatrix"/> estimează.
/// </summary>
public sealed class RoadMatrix
{
    private readonly OrderedDictionary<string, OrderedDictionary<string, double>> km = [];
    private readonly OrderedDictionary<string, OrderedDictionary<string, double>> minutes = [];

    /// <summary>Câte drumuri (de la un punct la altul) are.</summary>
    public int Count => km.Values.Sum(row => row.Count);

    public void Set(string from, string to, double km, double minutes)
    {
        Row(this.km, from)[to] = km;
        Row(this.minutes, from)[to] = minutes;
    }

    public double? Km(string from, string to) => Find(km, from, to);

    public double? Minutes(string from, string to) => Find(minutes, from, to);

    public JsonObject ToJson() => new()
    {
        ["km"] = ToJson(km),
        ["min"] = ToJson(minutes),
    };

    private static OrderedDictionary<string, double> Row(OrderedDictionary<string, OrderedDictionary<string, double>> table, string from)
    {
        if (!table.TryGetValue(from, out var row))
        {
            table[from] = row = [];
        }

        return row;
    }

    private static double? Find(OrderedDictionary<string, OrderedDictionary<string, double>> table, string from, string to) =>
        table.TryGetValue(from, out var row) && row.TryGetValue(to, out var value) ? value : null;

    private static JsonObject ToJson(OrderedDictionary<string, OrderedDictionary<string, double>> table) =>
        new(table.Select(row => KeyValuePair.Create(
            row.Key,
            (JsonNode?)new JsonObject(row.Value.Select(cell => KeyValuePair.Create(cell.Key, (JsonNode?)cell.Value))))));
}
