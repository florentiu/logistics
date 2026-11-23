using Logistics.Domain.Fleet;
using Logistics.Domain.Geo;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning.Routing;
using Logistics.Domain.Settings;
using Logistics.Domain.Settings.Transport;

namespace Logistics.Domain.Planning;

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
    public Plan Compute(IReadOnlyList<Order> orders, IReadOnlyDictionary<string, MoveTarget> moves)
    {
        var assignments = orders.Select(order => Propose(order, moves.GetValueOrDefault(order.Number))).ToList();
        var routes = new FleetRoutes(EmptyRoutes(), rules).Build(assignments);
        Charge(assignments);

        // de aici planul e gata: fiecare comandă devine un rezultat care nu se mai schimbă
        // (Assignment nu are Equals propriu: cheia e chiar obiectul, după referință)
        var results = assignments.ToDictionary(a => a, a => a.Result());

        return new Plan(
            depot: depot,
            orders: [.. assignments.Select(a => results[a])],
            trips: [.. routes.Select(route => Trip.Of(route, rules, results))],
            realDistances: distances.IsReal,
            lanes: rules.Carriers.Lanes);
    }

    /// <summary>
    /// Planul confirmat al unei zile, refăcut din ce s-a păstrat la confirmare: fiecare comandă pe
    /// coloana ei, cu motivul de atunci, iar cursele cu opririle în ordinea confirmată. Nu se mai
    /// propune și nu se mai ordonează nimic; se calculează doar ce nu s-a păstrat: km, durata,
    /// volumul și costurile (cu distanțele și prețurile de acum).
    /// </summary>
    /// <param name="confirmed">Comenzile, cu rândul lor din planul confirmat, în ordinea din plan.</param>
    public Plan Confirmed(IReadOnlyList<(Order Order, PlanItem Item)> confirmed)
    {
        var assignments = confirmed.Select(c => Restore(c.Order, c.Item)).ToList();
        var routes = EmptyRoutes();
        foreach (var route in routes)
        {
            var stops = assignments
                .Select((assignment, i) => (Assignment: assignment, confirmed[i].Item))
                .Where(s => s.Assignment.Is(Method.Flota) && s.Item.VehicleId == route.Vehicle.Id)
                .OrderBy(s => s.Item.Stop ?? int.MaxValue);
            foreach (var (assignment, item) in stops)
            {
                route.Insert(assignment, new Insertion(0, route.Stops.Count));
                assignment.StopAt(route.Stops.Count, item.Reason);
            }
        }
        Charge(assignments);

        var results = assignments.ToDictionary(a => a, a => a.Result());

        return new Plan(
            depot: depot,
            orders: [.. assignments.Select(a => results[a])],
            trips: [.. routes.Select(route => Trip.Of(route, rules, results))],
            realDistances: distances.IsReal,
            lanes: rules.Carriers.Lanes);
    }

    /// <summary>O comandă pe coloana pe care a fost confirmată (un transportator șters rămâne după cheie).</summary>
    private Assignment Restore(Order order, PlanItem item)
    {
        var km = (int)Math.Round(distances.Km(depot.Point, order.Point), MidpointRounding.AwayFromZero);
        var big = rules.IsBig(order);

        return item.Lane == Method.Flota.Value ? new Assignment(order, km, big, false, null, Method.Flota, null, item.Reason)
            : item.Lane == Method.Neplanificat.Value ? new Assignment(order, km, big, false, null, Method.Neplanificat, null, item.Reason)
            : new Assignment(order, km, big, false, null, Method.Curierat, rules.Carriers.Get(item.Lane), item.Reason);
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
    private static void Charge(List<Assignment> assignments)
    {
        foreach (var order in assignments)
        {
            if (PlanningRules.ParcelCost(order.Carrier, order.Order) is { } cost)
            {
                order.Charge(cost);
            }
        }
    }
}
