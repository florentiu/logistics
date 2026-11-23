using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.Fleet;
using Logistics.Domain.History;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;

namespace Logistics.Domain.Loading;

/// <summary>
/// Încărcarea pe curse: legătura dintre planul confirmat (ce pleacă, cu ce mașină sau prin ce
/// transportator) și depozit (ce e cules). O încărcătură se încarcă doar când toate comenzile
/// ei sunt culese; atunci marfa lor iese din depozit (<see cref="PickingService"/>), iar
/// încărcarea rămâne scrisă, cu ora și omul, și în istoric.
/// </summary>
public sealed class LoadingService(
    IPlanRepository plans,
    IOrderRepository orders,
    IPickRepository picks,
    PickingService picking,
    IFleetRepository fleet,
    SettingsStore settings,
    ILoadRepository loads,
    IUnitOfWork unitOfWork,
    HistoryLog history,
    TimeProvider clock,
    ICurrentUser user)
{
    /// <summary>Planul care se încarcă acum: ultimul confirmat până azi, sau null.</summary>
    public Task<DateOnly?> CurrentDayAsync(CancellationToken cancellationToken = default) =>
        plans.LastConfirmedDayAsync(DateOnly.FromDateTime(clock.GetLocalNow().DateTime), cancellationToken);

    /// <summary>
    /// Încărcăturile planului confirmat al zilei: mașinile (după număr), apoi transportatorii
    /// (în ordinea din Setări). Gol dacă ziua nu e confirmată.
    /// </summary>
    public async Task<IReadOnlyList<Load>> LoadsAsync(DateOnly planDate, CancellationToken cancellationToken = default)
    {
        var items = (await plans.ConfirmedItemsAsync(planDate, cancellationToken).ConfigureAwait(false))
            .Where(i => i.Lane != Method.Neplanificat.Value)
            .ToList();
        if (items.Count == 0)
        {
            return [];
        }
        var numbers = items.Select(i => i.OrderNumber).ToList();
        var found = await orders.FindManyAsync(numbers, cancellationToken).ConfigureAwait(false);
        var lists = await picks.ForOrdersAsync(numbers, cancellationToken).ConfigureAwait(false);
        var loaded = await loads.OnAsync(planDate, cancellationToken).ConfigureAwait(false);
        var carriers = (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Rules.Carriers;
        var vehicles = new Dictionary<string, Vehicle>();
        foreach (var vehicle in await fleet.AllAsync(cancellationToken).ConfigureAwait(false))
        {
            vehicles[vehicle.Id] = vehicle;
        }
        var carrierIds = carriers.Ids;

        var groups = new OrderedDictionary<string, Group>(); // cheia încărcăturii → mașina, numele, locul în listă, comenzile
        foreach (var item in items)
        {
            if (!found.TryGetValue(item.OrderNumber, out var order))
            {
                continue; // nu mai e în bază
            }
            string key;
            if (item.Lane == Method.Flota.Value)
            {
                var vehicleId = item.VehicleId ?? "";
                var vehicle = vehicles.GetValueOrDefault(vehicleId);
                var title = vehicle?.Plate ?? $"Mașina {vehicleId}";
                key = Load.VehicleKey(vehicleId);
                groups.TryAdd(key, new Group(vehicle, title, $"0|{title}", ByStop: true));
            }
            else
            {
                var position = carrierIds.ToList().IndexOf(item.Lane);
                key = item.Lane;
                groups.TryAdd(key, new Group(null, carriers.Find(item.Lane)?.Name ?? item.Lane, string.Create(CultureInfo.InvariantCulture, $"1|{(position < 0 ? 999 : position):000}"), ByStop: false));
            }
            groups[key].Orders.Add(new LoadOrder(order, item.Stop, lists.GetValueOrDefault(item.OrderNumber)));
        }

        return
        [
            .. groups.OrderBy(g => g.Value.Sort, StringComparer.Ordinal).Select(g => new Load(
                planDate,
                g.Key,
                g.Value.Title,
                g.Value.Vehicle,
                g.Value.ByStop
                    // mașina: ultima oprire intră prima; transportatorul: după numărul comenzii
                    ? [.. g.Value.Orders.OrderByDescending(o => o.Stop ?? 0).ThenBy(o => o.Order.Number, StringComparer.Ordinal)]
                    : [.. g.Value.Orders.OrderBy(o => o.Order.Number, StringComparer.Ordinal)],
                loaded.GetValueOrDefault(g.Key))),
        ];
    }

    /// <summary>
    /// S-a încărcat: marfa culeasă a comenzilor iese din depozit, iar încărcarea rămâne scrisă.
    /// Totul e o singură unitate de lucru: dacă un pas nu se poate face, nicio comandă nu iese din
    /// depozit și încărcătura rămâne de încărcat.
    /// </summary>
    public async Task<Load> LoadAsync(DateOnly planDate, string key, CancellationToken cancellationToken = default)
    {
        await unitOfWork.RunAsync(
            async () =>
            {
                var load = await FindAsync(planDate, key, cancellationToken).ConfigureAwait(false);
                if (load.Loaded is { } done)
                {
                    throw new InvalidLoadException($"{load.Title} e încărcată deja (la {done.At.ToString("HH:mm", CultureInfo.InvariantCulture)}, de {done.By}).");
                }
                var waiting = load.Waiting.Select(o => o.Order.Number).ToList();
                if (waiting.Count > 0)
                {
                    throw new InvalidLoadException($"{load.Title}: " + (waiting.Count == 1
                        ? $"comanda {waiting[0]} nu e culeasă. Culege-o întâi."
                        : $"{waiting.Count} comenzi nu sunt culese ({string.Join(", ", waiting.Take(5))}{(waiting.Count > 5 ? " …" : "")}). Culege-le întâi."));
                }

                // cele încărcate deja pe comandă, din Culegere, nu mai ies o dată
                var picked = new List<int>();
                foreach (var order in load.Orders)
                {
                    if (order.Pick is { Status: PickStatus.Picked, Id: { } id })
                    {
                        picked.Add(id);
                    }
                }
                await picking.LoadAsync(picked, cancellationToken).ConfigureAwait(false);
                await loads.SaveAsync(new Loaded(planDate, key, load.Title, load.Orders.Count, load.Parcels, clock.GetLocalNow(), user.Actor.Name), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.LoadDone, load.Title, new JsonObject
                {
                    ["plan"] = planDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["orders"] = load.Orders.Count,
                    ["parcels"] = load.Parcels,
                }, cancellationToken).ConfigureAwait(false);

                return load;
            },
            cancellationToken).ConfigureAwait(false);

        return await FindAsync(planDate, key, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Load> FindAsync(DateOnly planDate, string key, CancellationToken cancellationToken) =>
        (await LoadsAsync(planDate, cancellationToken).ConfigureAwait(false)).FirstOrDefault(l => l.Key == key)
        ?? throw new InvalidLoadException($"Nu există încărcătura aceasta în planul confirmat din {planDate.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}.");

    /// <summary>O încărcătură cât se adună: mașina, numele, după ce se ordonează și comenzile.</summary>
    private sealed record Group(Vehicle? Vehicle, string Title, string Sort, bool ByStop)
    {
        public List<LoadOrder> Orders { get; } = [];
    }
}
