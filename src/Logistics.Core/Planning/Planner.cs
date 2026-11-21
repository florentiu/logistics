using Logistics.Fleet;
using Logistics.Geo;
using Logistics.Orders;
using Logistics.Routing;
using Logistics.Settings;
using Logistics.Transport;

namespace Logistics.Planning;

/// <summary>
/// Planul unei zile (doar calcul, fără bază de date).
/// </summary>
/// <remarks>
/// Planificarea se face pe trasee, nu pe regiuni. Coletele sunt de obicei ușoare, dar ocupă
/// loc, așa că se calculează după volum și număr de cutii, nu după greutate.
/// <list type="number">
/// <item>Propunerea de pornire: comenzile mari pleacă cu flota proprie, cele mici prin
/// curierul zonei. Mutările dispecerului au prioritate.</item>
/// <item>Cursele flotei (<see cref="FleetRoutes"/>): comenzile mari, apoi cele mici aflate pe drum.</item>
/// <item>Costurile: curierii pe colet, flota pe km.</item>
/// </list>
/// Distanțele sunt reale când le avem de la serverul de rutare, altfel estimate
/// (<see cref="DistanceMatrix"/>).
/// </remarks>
public sealed class Planner(PlanningRules rules, IReadOnlyList<Vehicle> fleet, Depot depot, DistanceMatrix distances)
{
    /// <param name="orders">Comenzile planului, în ordinea primirii.</param>
    /// <param name="moves">Nr. comandă → unde a mutat-o dispecerul.</param>
    /// <param name="now">Ora calculului.</param>
    public Plan Compute(IReadOnlyList<Order> orders, IReadOnlyDictionary<string, MoveTarget> moves, DateTimeOffset now)
    {
        var assignments = orders.Select(order => Propose(order, moves.GetValueOrDefault(order.Number))).ToList();
        var routes = new FleetRoutes(EmptyRoutes(), rules).Build(assignments);
        var saved = Charge(assignments);

        // de aici planul e gata: fiecare comandă devine un rezultat care nu se mai schimbă
        // (Assignment nu are Equals propriu: cheia e chiar obiectul, după referință)
        var results = assignments.ToDictionary(a => a, a => a.Result());

        return new Plan(
            depot: depot,
            orders: [.. assignments.Select(a => results[a])],
            trips: [.. routes.Select(route => Trip.Of(route, rules, results))],
            realDistances: distances.IsReal,
            savedOnTheWay: saved,
            lanes: rules.Carriers.Lanes,
            now: now);
    }

    /// <summary>1. Propunerea de pornire pentru o comandă.</summary>
    private Assignment Propose(Order order, MoveTarget? move)
    {
        var km = (int)Math.Round(distances.Km(depot.Point, order.Point), MidpointRounding.AwayFromZero);
        var big = rules.IsBig(order);

        if (move is not null)
        {
            if (move.CarrierId is not null)
            {
                return rules.Carriers.Find(move.CarrierId) is { } chosen
                    ? new Assignment(order, km, big, true, null, Method.Curierat, chosen, "Mutată manual")
                    : new Assignment(order, km, big, true, null, Method.Neplanificat, null, "Transportatorul ales nu mai e în Setări");
            }
            var pinned = move.VehicleId is not null && fleet.Any(v => v.Id == move.VehicleId) ? move.VehicleId : null;

            return new Assignment(order, km, big, true, pinned, move.Method, null, "Mutată manual");
        }
        if (big)
        {
            return new Assignment(order, km, true, false, null, Method.Flota, null, "Comandă mare");
        }

        var carrier = rules.SmallCarrierFor(order.Zone);
        var zone = Locations.Zones.GetValueOrDefault(order.Zone, order.Zone);

        return new Assignment(order, km, false, false, null, Method.Curierat, carrier, $"Comandă mică, nu e pe drumul mașinii · {zone} → {carrier.Name}");
    }

    private List<Route> EmptyRoutes() => [.. fleet.Select(vehicle => new Route(vehicle, depot.Point, distances))];

    /// <summary>3. Costul pe colet pentru transportatori.</summary>
    /// <returns>Cât economisim cu comenzile mici luate pe drum.</returns>
    private double Charge(List<Assignment> assignments)
    {
        var saved = 0.0;
        foreach (var order in assignments)
        {
            if (PlanningRules.ParcelCost(order.Carrier, order.Order) is { } cost)
            {
                order.Charge(cost);
            }
            if (order.IsOnTheWay)
            {
                saved += rules.CourierCost(order.Order);
            }
        }

        return saved;
    }
}
