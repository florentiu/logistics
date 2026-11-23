using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.Fleet;
using Logistics.Domain.History;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning.Routing;
using Logistics.Domain.Settings;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Planning;

/// <summary>
/// Planul de azi și ce face dispecerul cu el: îl calculează, mută comenzi, îl confirmă.
/// Orice schimbare (mutări, setări) îl face din nou neconfirmat. Mutările și confirmarea
/// rămân în istoric (cine, când, de unde → unde).
/// </summary>
/// <remarks>
/// Planul de azi = comenzile primite de ieri de la ora limită până azi la ora limită. Ce
/// intră azi după ora limită merge în planul de mâine. Unde pleacă o comandă oarecare (pagina
/// Comenzi) spune <see cref="TransportLookup"/>.
/// </remarks>
/// <param name="orders">Comenzile.</param>
/// <param name="fleet">Flota.</param>
/// <param name="settings">Setările firmei.</param>
/// <param name="plans">Mutările și planurile confirmate.</param>
/// <param name="roads">Distanțele reale (sau estimări).</param>
/// <param name="clock">Ceasul.</param>
/// <param name="history">Istoricul firmei.</param>
/// <param name="observers">Cine află când se confirmă planul (observatorii înscriși).</param>
public sealed class PlanService(
    IOrderRepository orders,
    IFleetRepository fleet,
    SettingsStore settings,
    IPlanRepository plans,
    IRoadNetwork roads,
    TimeProvider clock,
    HistoryLog history,
    IEnumerable<IPlanObserver>? observers = null)
{
    private DayPlan? cache;

    // ---------- Setări (o schimbare face planul de azi din nou neconfirmat) ----------

    public Task<CompanySettings> SettingsAsync(CancellationToken cancellationToken = default) => settings.LoadAsync(cancellationToken);

    public async Task SaveSettingsAsync(CompanySettings changed, CancellationToken cancellationToken = default)
    {
        await settings.SaveAsync(changed, cancellationToken).ConfigureAwait(false);
        await UnconfirmAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ResetSettingsAsync(CancellationToken cancellationToken = default)
    {
        await settings.ResetAsync(cancellationToken).ConfigureAwait(false);
        await UnconfirmAsync(cancellationToken).ConfigureAwait(false);
    }

    // ---------- Flotă și mutări ----------

    public Task<IReadOnlyList<Vehicle>> FleetAsync(CancellationToken cancellationToken = default) => fleet.AllAsync(cancellationToken);

    /// <summary>Nr. comandă → unde a mutat-o dispecerul.</summary>
    public Task<IReadOnlyDictionary<string, MoveTarget>> MovesAsync(CancellationToken cancellationToken = default) => plans.MovesAsync(cancellationToken);

    /// <summary>Se poate muta o comandă acolo? null sau "" = înapoi la propunerea automată.</summary>
    /// <param name="target">Ce a trimis pagina: „curier”, „vehicle:v1”, sau nimic.</param>
    /// <param name="cancellationToken">Oprește verificarea.</param>
    public async Task<bool> IsTargetAsync(string? target, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(target))
        {
            return true;
        }
        if (MoveTarget.Parse(target) is not { } move)
        {
            return false;
        }
        if (move.CarrierId is not null)
        {
            return (await SettingsAsync(cancellationToken).ConfigureAwait(false)).Rules.Carriers.Find(move.CarrierId) is not null;
        }

        return move.VehicleId is null || (await FleetAsync(cancellationToken).ConfigureAwait(false)).Any(v => v.Id == move.VehicleId);
    }

    /// <param name="numbers">Comenzile mutate.</param>
    /// <param name="target">Unde; null = înapoi la propunerea automată.</param>
    /// <param name="cancellationToken">Oprește mutarea.</param>
    public async Task MoveAsync(IEnumerable<string> numbers, MoveTarget? target, CancellationToken cancellationToken = default)
    {
        var before = await plans.MovesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var number in numbers)
        {
            var from = before.GetValueOrDefault(number);
            if ((from?.ToString() ?? "") == (target?.ToString() ?? ""))
            {
                continue; // e deja acolo
            }
            if (target is null)
            {
                await plans.DeleteMoveAsync(number, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await plans.SaveMoveAsync(number, target, clock.GetLocalNow(), cancellationToken).ConfigureAwait(false);
            }
            await history.RecordAsync(HistoryAction.PlanMove, number, new JsonObject
            {
                ["from"] = from?.ToString(),
                ["from_label"] = await DescribeAsync(from, cancellationToken).ConfigureAwait(false),
                ["to"] = target?.ToString(),
                ["to_label"] = await DescribeAsync(target, cancellationToken).ConfigureAwait(false),
            }, cancellationToken).ConfigureAwait(false);
        }
        await UnconfirmAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ClearMovesAsync(CancellationToken cancellationToken = default)
    {
        var count = (await plans.MovesAsync(cancellationToken).ConfigureAwait(false)).Count;
        await plans.ClearMovesAsync(cancellationToken).ConfigureAwait(false);
        if (count > 0)
        {
            await history.RecordAsync(HistoryAction.PlanMovesCleared, Today(), new JsonObject { ["count"] = count }, cancellationToken).ConfigureAwait(false);
        }
        await UnconfirmAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Unde e o comandă, pentru oameni: „Propunerea automată”, „Curier”, „Mașina B 01 LOG”.</summary>
    private async Task<string> DescribeAsync(MoveTarget? target, CancellationToken cancellationToken)
    {
        if (target is null)
        {
            return "Propunerea automată";
        }
        if (target.CarrierId is not null)
        {
            return (await SettingsAsync(cancellationToken).ConfigureAwait(false)).Rules.Carriers.Get(target.CarrierId).Name;
        }
        if (target.VehicleId is null)
        {
            return target.Method == Method.Flota ? target.Method.Title : target.Method.Label;
        }
        var vehicle = (await FleetAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(v => v.Id == target.VehicleId);

        return "Mașina " + (vehicle?.Plate ?? target.VehicleId); // poate fi scoasă între timp din flotă
    }

    // ---------- Planul ----------

    /// <summary>Distanțele dintre depozit și comenzi: reale, dacă serverul de rutare răspunde.</summary>
    private async Task<DistanceMatrix> DistancesAsync(Depot depot, IReadOnlyList<Order> list, CancellationToken cancellationToken) =>
        new(await roads.MatrixAsync([depot.Point, .. list.Select(o => o.Point)], cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Planul de azi (ziua de pe ceas), calculat din comenzi, setări și mutări. Se calculează o
    /// dată pe zi; orice schimbare (mutare, setări) îl calculează din nou.
    /// </summary>
    public async Task<DayPlan> PlanAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetLocalNow();
        if (cache?.Date != DateOnly.FromDateTime(now.DateTime))
        {
            cache = await ComputeAsync(now, cancellationToken).ConfigureAwait(false);
        }

        return cache;
    }

    private async Task<DayPlan> ComputeAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var current = await SettingsAsync(cancellationToken).ConfigureAwait(false);
        var vehicles = await FleetAsync(cancellationToken).ConfigureAwait(false);
        var moves = await MovesAsync(cancellationToken).ConfigureAwait(false);
        var date = DateOnly.FromDateTime(now.DateTime);
        var (from, to) = current.WindowFor(date);

        var window = await orders.BetweenAsync(from, to, cancellationToken).ConfigureAwait(false);
        var planner = new Planner(current.Rules, vehicles, current.Depot, await DistancesAsync(current.Depot, window, cancellationToken).ConfigureAwait(false));
        var numbers = window.Select(o => o.Number).ToHashSet();

        // copii care nu se pot schimba: planul doar se citește, oricum ar da listele repository-ul
        return new DayPlan(
            Date: date,
            From: from,
            To: to,
            Settings: current,
            Fleet: [.. vehicles],
            Plan: planner.Compute(window, moves),
            Tomorrow: [.. await orders.BetweenAsync(to, null, cancellationToken).ConfigureAwait(false)],
            ConfirmedAt: await plans.ConfirmedAtAsync(date, cancellationToken).ConfigureAwait(false),
            MovesCount: moves.Keys.Count(numbers.Contains),
            Now: now);
    }

    /// <summary>
    /// Planul confirmat al unei zile, doar de citit (Curse și Planificare, pentru altă zi decât azi),
    /// refăcut din ce s-a păstrat la confirmare: coloanele, mașinile, ordinea opririlor și motivele.
    /// Null dacă ziua nu e confirmată. Comenzile șterse între timp din bază nu mai apar.
    /// </summary>
    public async Task<DayPlan?> ConfirmedAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        if (await plans.ConfirmedAtAsync(day, cancellationToken).ConfigureAwait(false) is not { } confirmedAt)
        {
            return null;
        }
        var items = await plans.ConfirmedItemsAsync(day, cancellationToken).ConfigureAwait(false);
        var found = await orders.FindManyAsync([.. items.Select(i => i.OrderNumber)], cancellationToken).ConfigureAwait(false);
        List<(Order Order, PlanItem Item)> confirmed = [.. items.Where(i => found.ContainsKey(i.OrderNumber)).Select(i => (found[i.OrderNumber], i))];
        var current = await SettingsAsync(cancellationToken).ConfigureAwait(false);
        var vehicles = await FleetAsync(cancellationToken).ConfigureAwait(false);
        var distances = await DistancesAsync(current.Depot, [.. confirmed.Select(c => c.Order)], cancellationToken).ConfigureAwait(false);
        var (from, to) = current.WindowFor(day);

        return new DayPlan(
            Date: day,
            From: from,
            To: to,
            Settings: current,
            Fleet: [.. vehicles],
            Plan: new Planner(current.Rules, vehicles, current.Depot, distances).Confirmed(confirmed),
            Tomorrow: [],
            ConfirmedAt: confirmedAt,
            MovesCount: 0,
            Now: clock.GetLocalNow());
    }

    /// <summary>
    /// Confirmă planul de azi, calculat chiar acum. Aruncă <see cref="DomainException"/> dacă mai
    /// e ceva de rezolvat.
    /// </summary>
    public async Task<DayPlan> ConfirmAsync(CancellationToken cancellationToken = default)
    {
        cache = null;
        var day = await PlanAsync(cancellationToken).ConfigureAwait(false);

        var open = day.Plan.OrdersWith(Method.Neplanificat).Count;
        if (open > 0)
        {
            throw new DomainException($"Mai ai {open} {(open == 1 ? "comandă neplanificată" : "comenzi neplanificate")}. Rezolvă-le înainte de confirmare.");
        }
        var overloaded = day.Plan.OverloadedTrips().Select(t => t.Vehicle.Plate).ToList();
        if (overloaded.Count > 0)
        {
            throw new DomainException($"{string.Join(", ", overloaded)} e supraîncărcată. Mută câteva comenzi.");
        }

        await plans.SaveSnapshotAsync(day.Date, clock.GetLocalNow(), day.Plan.Orders, cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.PlanConfirmed, Day(day.Date), new JsonObject
        {
            ["orders"] = day.Plan.Orders.Count,
            ["trips"] = day.Plan.Trips.Count(t => !t.IsEmpty),
        }, cancellationToken).ConfigureAwait(false);
        cache = null;

        var confirmed = await PlanAsync(cancellationToken).ConfigureAwait(false);
        foreach (var observer in observers ?? [])
        {
            await observer.ConfirmedAsync(confirmed, cancellationToken).ConfigureAwait(false);
        }

        return confirmed;
    }

    /// <summary>Orice schimbare face planul de azi din nou neconfirmat.</summary>
    public async Task UnconfirmAsync(CancellationToken cancellationToken = default)
    {
        await plans.DeleteSnapshotAsync(DateOnly.FromDateTime(clock.GetLocalNow().DateTime), cancellationToken).ConfigureAwait(false);
        cache = null;
    }

    private string Today() => Day(DateOnly.FromDateTime(clock.GetLocalNow().DateTime));

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
