using System.Text.Json.Nodes;
using Tms.Geo;
using Tms.Settings;
using Tms.Shared;
using Tms.Transport;

namespace Tms.Planning;

/// <summary>
/// Ce a hotărât planificarea pentru comenzile unei zile: pe unde pleacă fiecare comandă și
/// cursele flotei. Îl face <see cref="Planner"/>; după aceea doar se citește.
/// </summary>
/// <param name="depot">Depozitul.</param>
/// <param name="orders">Comenzile, în ordinea primirii.</param>
/// <param name="trips">Câte o cursă pe mașină, în ordinea din flotă.</param>
/// <param name="realDistances">Distanțele vin de la serverul de rutare.</param>
/// <param name="savedOnTheWay">Lei economisiți cu comenzile mici luate pe drum.</param>
/// <param name="lanes">Coloanele: neplanificat, flota, apoi transportatorii.</param>
/// <param name="now">Ora calculului (pentru „ieri 14:05”).</param>
public sealed class Plan(
    Depot depot,
    IReadOnlyList<PlannedOrder> orders,
    IReadOnlyList<Trip> trips,
    bool realDistances,
    double savedOnTheWay,
    IReadOnlyList<string> lanes,
    DateTimeOffset now)
{
    public Depot Depot { get; } = depot;

    public IReadOnlyList<PlannedOrder> Orders { get; } = orders;

    public IReadOnlyList<Trip> Trips { get; } = trips;

    public bool RealDistances { get; } = realDistances;

    public double SavedOnTheWay { get; } = savedOnTheWay;

    public IReadOnlyList<string> Lanes { get; } = lanes;

    public PlannedOrder? Order(string number) => Orders.FirstOrDefault(o => o.Order.Number == number);

    public Trip? Trip(string vehicleId) => Trips.FirstOrDefault(t => t.Vehicle.Id == vehicleId);

    public IReadOnlyList<PlannedOrder> OrdersWith(Method method) => [.. Orders.Where(o => o.Is(method))];

    /// <summary>Comenzile dintr-o coloană („flota”, „platforma” …).</summary>
    public IReadOnlyList<PlannedOrder> OrdersIn(string lane) => [.. Orders.Where(o => o.Lane == lane)];

    public IReadOnlyList<string> NumbersIn(string lane) => [.. OrdersIn(lane).Select(o => o.Order.Number)];

    /// <summary>Comenzile mici luate de mașini pentru că sunt pe drum.</summary>
    public IReadOnlyList<PlannedOrder> OnTheWay() => [.. Orders.Where(o => o.OnTheWay)];

    /// <summary>Cursele încărcate peste volumul util.</summary>
    public IReadOnlyList<Trip> OverloadedTrips() => [.. Trips.Where(t => t.Overloaded)];

    public IReadOnlyList<string> Numbers(Method method) => [.. OrdersWith(method).Select(o => o.Order.Number)];

    /// <summary>Forma din JSON-ul planului.</summary>
    public JsonObject ToJson() => new()
    {
        ["depot"] = new JsonObject { ["name"] = Depot.Name, ["lat"] = Depot.Point.Lat, ["lng"] = Depot.Point.Lng },
        ["orders"] = new JsonArray([.. Orders.Select(o => (JsonNode?)o.ToJson(now))]),
        ["vehicles"] = new JsonArray([.. Trips.Select(t => (JsonNode?)t.ToJson(now))]),
        ["totals"] = Totals(),
        ["byZone"] = ByZone(),
        ["onTheWay"] = new JsonObject { ["count"] = OnTheWay().Count, ["saved"] = Rounding.Round(SavedOnTheWay) },
        ["distances"] = RealDistances ? "reale" : "estimate",
    };

    /// <summary>Pe fiecare coloană (metodă sau transportator): câte comenzi, kg, m³, colete și cât costă.</summary>
    private JsonObject Totals()
    {
        var totals = new JsonObject();
        foreach (var lane in Lanes)
        {
            var list = OrdersIn(lane);
            totals[lane] = new JsonObject
            {
                ["count"] = list.Count,
                ["kg"] = Sum(list.Select(o => o.Order.Kg)),
                ["m3"] = Sum(list.Select(o => o.Order.M3)),
                ["parcels"] = list.Sum(o => o.Order.Parcels),
                ["cost"] = lane == Method.Flota.Value ? Sum(Trips.Select(t => t.Cost)) : Sum(list.Select(o => o.Cost)),
            };
        }

        return totals;
    }

    /// <summary>Pe fiecare zonă: câte comenzi are și pe unde pleacă.</summary>
    private JsonArray ByZone()
    {
        var rows = new JsonArray();
        foreach (var (id, name) in Locations.Zones)
        {
            var list = Orders.Where(o => o.Order.Zone == id).ToList();
            var row = new JsonObject { ["id"] = id, ["name"] = name, ["total"] = list.Count };
            foreach (var lane in Lanes)
            {
                row[lane] = list.Count(o => o.Lane == lane);
            }
            rows.Add(row);
        }

        return rows;
    }

    /// <summary>Suma, adunată în ordine (ca în PHP), ca rezultatul să fie același până la ultima zecimală.</summary>
    private static double Sum(IEnumerable<double> values)
    {
        var sum = 0.0;
        foreach (var value in values)
        {
            sum += value;
        }

        return sum;
    }
}
