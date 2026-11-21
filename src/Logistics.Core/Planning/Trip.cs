using System.Text.Json.Nodes;
using Logistics.Fleet;
using Logistics.Settings;

namespace Logistics.Planning;

/// <summary>Cursa unei mașini în planul zilei, gata făcută: opririle în ordine, km, timp și cost.</summary>
/// <param name="Vehicle">Mașina.</param>
/// <param name="Stops">Comenzile, în ordinea opririlor.</param>
/// <param name="Destination">Localitatea capătului cursei.</param>
/// <param name="M3">Volumul încărcat.</param>
/// <param name="CapacityM3">Volumul mașinii.</param>
/// <param name="Km">Lungimea drumului.</param>
/// <param name="Minutes">Durata drumului.</param>
/// <param name="Cost">Km × lei pe km.</param>
/// <param name="Overloaded">Încărcată peste volumul util.</param>
/// <param name="TooLong">Mai lungă decât permit Setările.</param>
public sealed record Trip(
    Vehicle Vehicle,
    IReadOnlyList<PlannedOrder> Stops,
    string? Destination,
    double M3,
    double CapacityM3,
    int Km,
    int Minutes,
    double Cost,
    bool Overloaded,
    bool TooLong)
{
    /// <summary>Din cursa construită de <see cref="FleetRoutes"/>.</summary>
    /// <param name="route">Cursa.</param>
    /// <param name="rules">Costul pe km și lungimea maximă.</param>
    /// <param name="results">Rezultatul fiecărei comenzi (aceleași obiecte ca în <see cref="Plan"/>).</param>
    public static Trip Of(Route route, PlanningRules rules, IReadOnlyDictionary<Assignment, PlannedOrder> results)
    {
        var km = (int)Math.Round(route.Km, MidpointRounding.AwayFromZero);

        return new Trip(
            Vehicle: route.Vehicle,
            Stops: [.. route.Stops.Select(stop => results[stop])],
            Destination: route.Destination()?.Order.City,
            M3: route.M3,
            CapacityM3: route.CapacityM3,
            Km: km,
            Minutes: (int)Math.Round(route.Minutes, MidpointRounding.AwayFromZero),
            Cost: km * rules.CostPerKm,
            Overloaded: route.IsOverloaded,
            TooLong: km > rules.MaxRouteKm);
    }

    /// <summary>Mașina nu pleacă azi.</summary>
    public bool IsEmpty => Stops.Count == 0;

    /// <summary>Oprirea comenzii date, dacă e pe cursa asta.</summary>
    public PlannedOrder? StopFor(string orderNumber) => Stops.FirstOrDefault(stop => stop.Order.Number == orderNumber);

    /// <summary>Forma din JSON-ul planului („vehicles”).</summary>
    public JsonObject ToJson(DateTimeOffset now)
    {
        var json = Vehicle.ToJson();
        json["orders"] = new JsonArray([.. Stops.Select(o => (JsonNode?)o.ToJson(now))]);
        json["destination"] = Destination;
        json["m3"] = M3;
        json["capacityM3"] = CapacityM3;
        json["km"] = Km;
        json["minutes"] = Minutes;
        json["cost"] = Cost;
        json["overM3"] = Overloaded;
        json["overKm"] = TooLong;

        return json;
    }
}
