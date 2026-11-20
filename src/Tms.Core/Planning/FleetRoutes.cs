using Tms.Orders;
using Tms.Settings;
using Tms.Shared;
using Tms.Transport;

namespace Tms.Planning;

/// <summary>
/// Cursele flotei proprii, construite pe rând, după reguli.
/// </summary>
/// <remarks>
/// <list type="number">
/// <item>Comenzile mutate de dispecer pe flotă intră oricum: pe mașina aleasă sau unde
/// ocolul e cel mai mic.</item>
/// <item>Comenzile mari, de la cea mai îndepărtată: intră pe drumul unei curse pornite (ocol
/// de cel mult MaxDetourBigKm), iar doar dacă nu încap pe niciuna pornesc o mașină liberă.</item>
/// <item>Comenzile mici aflate pe drumul unei curse (ocol de cel mult MaxDetourKm) urcă în
/// mașină, începând cu cel mai mic ocol.</item>
/// <item>Ordinea opririlor se scurtează (2-opt) și fiecare comandă își primește motivul.</item>
/// </list>
/// </remarks>
public sealed class FleetRoutes
{
    private readonly PlanningRules rules;

    /// <summary>Mașina → cursa ei, în ordinea din flotă.</summary>
    private readonly OrderedDictionary<string, Route> routes = [];

    /// <param name="routes">Câte o cursă goală pentru fiecare mașină.</param>
    /// <param name="rules">Pragurile din Setări.</param>
    public FleetRoutes(IEnumerable<Route> routes, PlanningRules rules)
    {
        this.rules = rules;
        foreach (var route in routes)
        {
            this.routes[route.Vehicle.Id] = route;
        }
    }

    public IReadOnlyList<Route> Build(IReadOnlyList<Assignment> orders)
    {
        PlaceManual(orders);
        PlaceBig(orders);
        PickUpOnTheWay(orders);
        Finish();

        return [.. routes.Values];
    }

    /// <summary>1. Comenzile mutate de dispecer pe flotă.</summary>
    private void PlaceManual(IReadOnlyList<Assignment> orders)
    {
        foreach (var order in orders.Where(o => o.Manual && o.Is(Method.Flota)))
        {
            var route = order.PinnedVehicle is not null ? routes[order.PinnedVehicle] : LeastDetour(order.Order);
            route?.Insert(order, route.InsertionOf(order.Order));
        }
    }

    /// <summary>Cursa unde comanda lungește cel mai puțin drumul (dintre cele unde încape, dacă sunt).</summary>
    private Route? LeastDetour(Order order)
    {
        var roomy = routes.Values.Where(r => r.Fits(order)).ToList();

        return (roomy.Count > 0 ? roomy : [.. routes.Values])
            .OrderBy(r => r.InsertionOf(order).ExtraKm)
            .FirstOrDefault();
    }

    /// <summary>2. Comenzile mari, de la cea mai îndepărtată.</summary>
    private void PlaceBig(IReadOnlyList<Assignment> orders)
    {
        foreach (var order in orders.Where(o => o.Is(Method.Flota) && !o.Manual).OrderByDescending(o => o.Km).ToList())
        {
            PlaceOneBig(order);
        }
    }

    private void PlaceOneBig(Assignment order)
    {
        (Route Route, Insertion At)? best = null;
        var blocked = Blocked.Space;
        var minDetour = double.PositiveInfinity;

        foreach (var route in routes.Values)
        {
            if (!route.Fits(order.Order))
            {
                continue;
            }
            var at = route.InsertionOf(order.Order);
            if (!route.IsEmpty && at.ExtraKm > rules.MaxDetourBigKm)
            {
                minDetour = Math.Min(minDetour, at.ExtraKm);
                blocked = blocked == Blocked.Route ? Blocked.Route : Blocked.Detour;
                continue;
            }
            if (route.Km + at.ExtraKm > rules.MaxRouteKm)
            {
                blocked = Blocked.Route;
                continue;
            }
            if (best is not { } current || IsBetter(route, at, current.Route, current.At))
            {
                best = (route, at);
            }
        }

        if (best is { } chosen)
        {
            chosen.Route.Insert(order, chosen.At);
        }
        else
        {
            order.LeaveUnplanned(WhyNotPlaced(order, blocked, minDetour));
        }
    }

    /// <summary>
    /// O cursă pornită înaintea unei mașini noi, oricare ar fi ocolul (în limitele din Setări).
    /// Apoi ocolul cel mai mic, iar la egalitate mașina cea mai mare.
    /// </summary>
    /// <remarks>
    /// În PHP regula era un „cost” de 50 km pus pe o mașină nouă (<c>START_KM</c>). Pe distanțe
    /// unde ocolul printr-o cursă pornită nu e mai lung decât drumul dus-întors al unei mașini
    /// noi (cum sunt estimările), dădea același rezultat.
    /// </remarks>
    private static bool IsBetter(Route route, Insertion at, Route current, Insertion currentAt)
    {
        if (route.IsEmpty != current.IsEmpty)
        {
            return !route.IsEmpty;
        }

        return at.ExtraKm < currentAt.ExtraKm - 1e-6
            || (Math.Abs(at.ExtraKm - currentAt.ExtraKm) <= 1e-6 && route.CapacityM3 > current.CapacityM3);
    }

    private string WhyNotPlaced(Assignment order, Blocked blocked, double minDetour)
    {
        var max = Texts.Number(rules.MaxRouteKm);

        return true switch
        {
            _ when 2 * order.Km > rules.MaxRouteKm => $"Comandă mare la {order.Km} km: dus-întors trece de {max} km pe zi",
            _ when blocked == Blocked.Route => $"Comandă mare: ar lungi cursele peste {max} km pe zi",
            _ when blocked == Blocked.Detour => $"Comandă mare: nu e pe drumul niciunei curse (ocol de {Texts.Number(Rounding.Round(minDetour))} km) și nu mai e mașină liberă",
            _ => "Comandă mare: nu mai e loc în mașinile flotei",
        };
    }

    /// <summary>3. Comenzile mici aflate pe drumul unei curse, începând cu cel mai mic ocol.</summary>
    private void PickUpOnTheWay(IReadOnlyList<Assignment> orders)
    {
        var small = orders.Where(o => !o.Big && !o.Manual).ToList();

        while (ClosestOnTheWay(small) is { } best)
        {
            best.Route.Insert(small[best.Index], best.At);
            small[best.Index].PickUpOnTheWay(best.At.ExtraKm);
            small.RemoveAt(best.Index);
        }
    }

    /// <summary>Comanda mică cu cel mai mic ocol față de o cursă pornită, în limitele din Setări.</summary>
    private (int Index, Route Route, Insertion At)? ClosestOnTheWay(List<Assignment> small)
    {
        (int Index, Route Route, Insertion At)? best = null;
        for (var i = 0; i < small.Count; i++)
        {
            foreach (var route in routes.Values)
            {
                if (route.IsEmpty || !route.Fits(small[i].Order))
                {
                    continue;
                }
                var at = route.InsertionOf(small[i].Order);
                if (at.ExtraKm <= rules.MaxDetourKm
                    && route.Km + at.ExtraKm <= rules.MaxRouteKm
                    && (best is not { } current || at.ExtraKm < current.At.ExtraKm))
                {
                    best = (i, route, at);
                }
            }
        }

        return best;
    }

    /// <summary>4. Ordinea opririlor și motivul fiecărei comenzi.</summary>
    private void Finish()
    {
        foreach (var route in routes.Values)
        {
            route.Optimize();
            var end = route.Destination();
            var toCity = end?.Order.City;

            for (var i = 0; i < route.Stops.Count; i++)
            {
                var order = route.Stops[i];
                order.StopAt(i + 1, true switch
                {
                    _ when order.Manual => "Mutată manual",
                    _ when order.IsOnTheWay => $"Pe drumul spre {toCity} · ocol {order.Detour} km",
                    _ when ReferenceEquals(order, end) => $"Comandă mare · capătul cursei ({order.Km} km)",
                    _ => $"Comandă mare · pe drumul spre {toCity}",
                });
            }
        }
    }

    /// <summary>De ce nu a intrat o comandă mare pe nicio cursă.</summary>
    private enum Blocked
    {
        Space,
        Detour,
        Route,
    }
}
