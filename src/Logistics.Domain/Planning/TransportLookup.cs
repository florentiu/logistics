using Logistics.Domain.Settings.Transport;

namespace Logistics.Domain.Planning;

/// <summary>
/// Unde pleacă o comandă oarecare (pagina Comenzi, foile comenzilor care nu sunt în planul
/// de azi): din planul de azi, mâine, din planul confirmat al zilei ei sau necunoscut. Doar
/// citește; planul de azi îl primește de la cine îl are deja, ca să nu se calculeze de două ori.
/// </summary>
public sealed class TransportLookup(IPlanRepository plans)
{
    /// <summary>Câte un transport pentru fiecare număr cerut, în ordinea cerută.</summary>
    public async Task<IReadOnlyDictionary<string, OrderTransport>> FindAsync(
        DayPlan day,
        IReadOnlyList<string> numbers,
        CancellationToken cancellationToken = default)
    {
        var found = new OrderedDictionary<string, OrderTransport>();
        if (numbers.Count == 0)
        {
            return found;
        }
        var known = Today(day);
        var missing = numbers.Where(n => !known.ContainsKey(n)).Distinct().ToList();
        if (missing.Count > 0)
        {
            var carriers = day.Settings.Rules.Carriers;
            foreach (var (number, confirmed) in await plans.ConfirmedLanesAsync(missing, cancellationToken).ConfigureAwait(false))
            {
                known[number] = carriers.Transport(confirmed.Lane, confirmed.Reason);
            }
        }

        foreach (var number in numbers)
        {
            found[number] = known.GetValueOrDefault(number) ?? OrderTransport.Unknown();
        }

        return found;
    }

    /// <summary>
    /// Numerele comenzilor după filtrul din pagina Comenzi (<see cref="OrderTransport.Filters"/>):
    /// o metodă (planul de azi și planurile confirmate) sau „mâine”.
    /// </summary>
    public async Task<IReadOnlyList<string>> NumbersWithAsync(DayPlan day, string filter, CancellationToken cancellationToken = default)
    {
        if (filter == OrderTransport.TomorrowKey)
        {
            return [.. day.Tomorrow.Select(o => o.Number)];
        }
        if (!day.Plan.Lanes.Contains(filter))
        {
            return [];
        }

        var live = day.Plan.NumbersIn(filter);
        var liveIds = day.Plan.Orders.Select(o => o.Order.Number).ToHashSet();
        var confirmed = await plans.ConfirmedNumbersInAsync(filter, cancellationToken).ConfigureAwait(false);

        // pentru comenzile din planul de azi contează calculul de acum, nu confirmarea veche
        return [.. live.Concat(confirmed.Where(n => !liveIds.Contains(n))).Distinct()];
    }

    /// <summary>Ce știm din ziua de azi: planul și ce trece pe mâine.</summary>
    private static Dictionary<string, OrderTransport> Today(DayPlan day)
    {
        var known = new Dictionary<string, OrderTransport>();
        foreach (var o in day.Plan.Orders)
        {
            known[o.Order.Number] = o.Transport();
        }
        foreach (var o in day.Tomorrow)
        {
            known[o.Number] = OrderTransport.Tomorrow(day.Settings.Cutoff);
        }

        return known;
    }
}
