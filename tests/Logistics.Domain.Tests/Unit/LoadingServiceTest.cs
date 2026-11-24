using System.Globalization;
using System.Text.Json;
using Logistics.Domain.Fleet;
using Logistics.Domain.History;
using Logistics.Domain.Loading;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using Microsoft.Extensions.Time.Testing;

namespace Logistics.Tests.Unit;

/// <summary>
/// Încărcarea pe curse, în memorie: încărcăturile planului confirmat (mașinile, cu ultima
/// oprire întâi, apoi transportatorii), starea lor după culegere, încărcarea (doar când tot e
/// cules; marfa iese din depozit) și ce rămâne scris.
/// </summary>
public sealed class LoadingServiceTest : IAsyncLifetime
{
    private static readonly DateOnly Plan = new(2026, 11, 19);

    private readonly FakeTimeProvider clock = TestClock.At(new DateTime(2026, 11, 19, 18, 30, 0));
    private readonly InMemoryLoads loads = new();
    private readonly InMemoryHistory history = new();
    private readonly InMemoryPicks picks = new();
    private readonly InMemoryPlans plans = new();
    private readonly InMemoryWarehouse warehouse = new();
    private readonly SettingsStore settings;
    private readonly InMemoryOrders orders = new(
    [
        OrderRow("CMD-1", [("SKU-1", 5)], parcels: 2),
        OrderRow("CMD-2", [("SKU-1", 3)]),
        OrderRow("CMD-3", [("SKU-1", 4)], parcels: 3),
        OrderRow("CMD-4", []), // fără produse din depozit
        OrderRow("CMD-5", [("SKU-1", 1)]),
    ]);

    public LoadingServiceTest() => settings = new SettingsStore(new InMemorySettings());

    public async ValueTask InitializeAsync()
    {
        foreach (var location in (Location[])[Location.Receiving(), Location.Dispatch(), Location.Rack("A", 1, 1)])
        {
            await warehouse.SaveLocationAsync(location);
        }
        var at = RomanianClock.At(new DateTime(2026, 11, 18, 10, 0, 0));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Receipt, "SKU-1", "Tricouri", "BUC", 100, null, Location.ReceivingCode, "AVZ-1", "Ana Test"));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Putaway, "SKU-1", "Tricouri", "BUC", 100, Location.ReceivingCode, "A-01-1", "AVZ-1", "Ana Test"));

        var carrier = (await settings.LoadAsync()).Rules.Carriers.Find("platforma");
        await plans.SaveSnapshotAsync(Plan, clock.GetLocalNow(),
        [
            await Planned("CMD-1", Method.Flota, vehicle: "V2", stop: 1),
            await Planned("CMD-2", Method.Flota, vehicle: "V2", stop: 2),
            await Planned("CMD-5", Method.Flota, vehicle: "V1", stop: 1),
            await Planned("CMD-4", Method.Curierat, carrier: carrier),
            await Planned("CMD-3", Method.Curierat, carrier: carrier),
        ]);
        await Picking().PrepareAllAsync(); // toate cele cu produse au listă (de cules)
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task TheLoadsAreTheTripsThenTheCarriersWithTheLastStopFirst()
    {
        var all = await Service().LoadsAsync(Plan);

        Assert.Equal(["flota:V1", "flota:V2", "platforma"], all.Select(l => l.Key)); // mașinile după număr, apoi transportatorii
        Assert.Equal(["B 01 LOG", "B 02 LOG", "Platformă curierat"], all.Select(l => l.Title));
        Assert.Equal(["CMD-2", "CMD-1"], Numbers(all[1])); // ultima oprire intră prima
        Assert.Equal(["CMD-3", "CMD-4"], Numbers(all[2]));
        Assert.Equal([true, true, false], all.Select(l => l.IsFleet));

        Assert.Equal((LoadStatus.Picking, 3), (all[1].Status, all[1].Parcels));
        Assert.Equal(["De cules", "Fără produse din depozit"], all[2].Orders.Select(o => o.State));
        Assert.Empty(await Service().LoadsAsync(new DateOnly(2026, 11, 18))); // zi neconfirmată: nimic
    }

    [Fact]
    public async Task ALoadLeavesOnlyWhenEverythingIsPickedAndTakesTheGoodsOut()
    {
        var service = Service();
        await Refused("B 02 LOG: 2 comenzi nu sunt culese (CMD-2, CMD-1). Culege-le întâi.", () => service.LoadAsync(Plan, "flota:V2"));

        await PickOrder("CMD-1");
        await Refused("B 02 LOG: comanda CMD-2 nu e culeasă. Culege-o întâi.", () => service.LoadAsync(Plan, "flota:V2"));
        await PickOrder("CMD-2");
        Assert.Equal(LoadStatus.Ready, (await service.LoadsAsync(Plan))[1].Status);
        Assert.Equal(8m, (await warehouse.StockAtAsync(Location.DispatchCode))[0].Quantity);

        clock.MoveTo(new DateTime(2026, 11, 20, 7, 0, 0));
        var load = await service.LoadAsync(Plan, "flota:V2");
        Assert.Equal(
            (LoadStatus.Loaded, "07:00", "Ana Test", 2, 3),
            (load.Status, load.Loaded?.At.ToString("HH:mm", CultureInfo.InvariantCulture), load.Loaded?.By, load.Loaded?.Orders, load.Loaded?.Parcels));
        Assert.Equal([PickStatus.Loaded, PickStatus.Loaded], load.Orders.Select(o => o.Pick?.Status));
        Assert.Empty(await warehouse.StockAtAsync(Location.DispatchCode)); // a ieșit din depozit

        var last = history.All[^1];
        Assert.Equal((HistoryAction.LoadDone, "B 02 LOG", "2 comenzi, 3 colete · planul din 19.11.2026"), (last.Action, last.Subject, last.Description()));
        Assert.Equal(2, history.All.Count(e => e.Action == HistoryAction.PickLoaded)); // și fiecare comandă, în istoric

        await Refused("B 02 LOG e încărcată deja (la 07:00, de Ana Test).", () => service.LoadAsync(Plan, "flota:V2"));
        await Refused("Nu există încărcătura aceasta în planul confirmat din 19.11.2026.", () => service.LoadAsync(Plan, "flota:V9"));
    }

    [Fact]
    public async Task AnOrderLoadedOnItsOwnOrWithNothingToPickDoesNotHoldTheLoad()
    {
        await PickOrder("CMD-3");
        var id = (await picks.ForOrderAsync("CMD-3"))!.Id!.Value;
        await Picking().LoadAsync(id); // încărcată pe comandă, din Culegere

        var load = await Service().LoadAsync(Plan, "platforma");

        Assert.Equal(LoadStatus.Loaded, load.Status);
        var dispatches = (await warehouse.MovesOnAsync(DateOnly.FromDateTime(clock.GetLocalNow().DateTime))).Where(m => m.Kind == MoveKind.Dispatch);
        Assert.Single(dispatches); // marfa comenzii a ieșit o singură dată
    }

    [Fact]
    public async Task ALoadHoldsTheStockOfAllItsOrdersOnceAtTheStart()
    {
        await PickOrder("CMD-1");
        await PickOrder("CMD-2");
        var before = warehouse.Locks.Count;

        await Service().LoadAsync(Plan, "flota:V2");

        // o singură blocare pentru amândouă comenzile, nu câte una pe comandă
        Assert.Equal(["SKU-1"], warehouse.Locks.Skip(before).Select(l => string.Join(",", l)));
    }

    [Fact]
    public async Task TheCurrentPlanIsTheLastOneConfirmedUntilToday()
    {
        await plans.SaveSnapshotAsync(new DateOnly(2026, 11, 21), clock.GetLocalNow(), []); // mâine, confirmat dinainte
        clock.MoveTo(new DateTime(2026, 11, 20, 7, 0, 0));

        Assert.Equal(Plan, await Service().CurrentDayAsync());
    }

    private LoadingService Service()
    {
        var fleet = new InMemoryFleet(
        [
            new Vehicle("V2", "B 02 LOG", "duba", 420, 200, 200, "Ion"),
            new Vehicle("V1", "B 01 LOG", "duba", 420, 200, 200),
        ]);

        return new LoadingService(plans, orders, picks, Picking(), fleet, settings, loads, new InMemoryUnitOfWork(), HistoryLog(), clock, User());
    }

    private PickingService Picking() => new(warehouse, picks, orders, new RotationPolicy(new InMemoryProducts(), new SettingsStore(new InMemorySettings()), new InMemoryLayouts()), new InMemoryUnitOfWork(), HistoryLog(), clock, User());

    private HistoryLog HistoryLog() => new(history, clock, User());

    private async Task PickOrder(string number) =>
        await Picking().PickAsync((await picks.ForOrderAsync(number))?.Id ?? throw new InvalidOperationException($"Fără listă: {number}"));

    private async Task<PlannedOrder> Planned(string number, Method method, string? vehicle = null, int? stop = null, Carrier? carrier = null) =>
        new((await orders.FindAsync(number))!, method, carrier, "", 10, false, false, null, vehicle, stop, false, null, 0);

    private static async Task Refused(string message, Func<Task> step) =>
        Assert.Equal(message, (await Assert.ThrowsAsync<InvalidLoadException>(step)).Message);

    private static FixedUser User() => new(new Actor(7, "Ana Test"));

    private static List<string> Numbers(Load load) => [.. load.Orders.Select(o => o.Order.Number)];

    /// <summary>O comandă primită pe 19.11, cu produsele date (cod, cantitate) și coletele ei.</summary>
    private static Order OrderRow(string number, (string Sku, int Quantity)[] products, int parcels = 1)
    {
        object[] lines = products.Length == 0
            ? [new { name = "Servicii de montaj", qty = 1 }]
            : [.. products.Select(p => new { sku = p.Sku, name = "Tricouri", qty = p.Quantity })];

        return TestOrders.FromErp(
            number,
            "2026-11-19 09:00:00",
            JsonSerializer.Serialize(Enumerable.Repeat(new { l = 60, w = 40, h = 40, kg = 7 }, parcels)),
            JsonSerializer.Serialize(lines));
    }
}
