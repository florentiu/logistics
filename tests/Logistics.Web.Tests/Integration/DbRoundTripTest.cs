using System.Globalization;
using System.Text.Json;
using Logistics.Domain.Containers;
using Logistics.Domain.Geo;
using Logistics.Domain.Inbound;
using Logistics.Domain.Loading;
using Logistics.Domain.Planning.Routing;
using Logistics.Domain.Settings;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Infrastructure.Containers;
using Logistics.Infrastructure.Fleet;
using Logistics.Infrastructure.Inbound;
using Logistics.Infrastructure.Loading;
using Logistics.Infrastructure.Orders;
using Logistics.Infrastructure.Planning;
using Logistics.Infrastructure.Settings;
using Logistics.Infrastructure.Warehouse;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Logistics.Web.Tests.Integration;

/// <summary>
/// Ce scriu repository-urile se citește înapoi la fel, în ordinea așteptată de logică: fiecare
/// interogare rulează măcar o dată pe baza de test, și fără paginile care o folosesc.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class DbRoundTripTest(TestDatabase database) : IAsyncLifetime
{
    private static readonly DateOnly Day = new(2026, 11, 18);

    private static readonly DateTimeOffset Now = RomanianClock.At(TestData.Now);

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task OrdersAndFleetComeBackAsInTheFixture()
    {
        await database.LoadFixtureAsync();
        var orders = new DbOrderRepository(database.Context, NullLogger<DbOrderRepository>.Instance);

        var window = await orders.BetweenAsync(new DateTime(2026, 11, 17, 16, 0, 0), new DateTime(2026, 11, 18, 16, 0, 0));
        Assert.Equal(InMemoryDomain.WindowNumbers(), window.Select(o => o.Number));
        Assert.Equal(window[0].ToJson(Now).ToJsonString(), (await orders.FindAsync(window[0].Number))?.ToJson(Now).ToJsonString());
        Assert.Null(await orders.FindAsync("CMD-99999"));
        var many = await orders.FindManyAsync([window[1].Number, window[0].Number, window[1].Number, "CMD-99999"]);
        Assert.Equal([window[0].Number, window[1].Number], many.Keys.Order()); // fiecare o dată, fără cele care nu există

        var fleet = await new DbFleetRepository(database.Context).AllAsync();
        Assert.Equal(TestData.Fleet().Select(v => v.Id), fleet.Select(v => v.Id));
    }

    [Fact]
    public async Task AnOrderWithBrokenDocumentsIsLeftOutNotTheWholeDay()
    {
        await database.LoadFixtureAsync();
        var orders = new DbOrderRepository(database.Context, NullLogger<DbOrderRepository>.Instance);
        var broken = InMemoryDomain.WindowNumbers()[1];
        // cantitatea ca text cu virgulă, cum n-ar trebui s-o trimită ERP-ul
        await database.ChangeAsync(db => db.Orders.Where(order => order.Number == broken).ExecuteUpdateAsync(set => set.SetProperty(order => order.Lines, """[{"sku": "P-1", "qty": "2,5"}]""")));

        var window = await orders.BetweenAsync(new DateTime(2026, 11, 17, 16, 0, 0), new DateTime(2026, 11, 18, 16, 0, 0));

        Assert.Equal(InMemoryDomain.WindowNumbers().Where(n => n != broken), window.Select(o => o.Number));
        Assert.Null(await orders.FindAsync(broken));
        Assert.False((await orders.FindManyAsync([broken])).ContainsKey(broken));
    }

    [Fact]
    public async Task SettingsAreOneRowOfJson()
    {
        var settings = new DbSettingsRepository(database.Context);
        Assert.Null(await settings.LoadAsync());

        await settings.SaveAsync(new SettingsDocument { Depot = "Brașov", MaxDetourKm = 20 });
        await settings.SaveAsync(new SettingsDocument { Depot = "Iași", MaxDetourKm = 25 });
        Assert.Equal(("Iași", 25.0), ((await settings.LoadAsync())!.Depot, (await settings.LoadAsync())!.MaxDetourKm));
        var stored = Assert.Single(await database.QueryAsync(db => db.Settings.Select(setting => setting.Value).ToListAsync()));
        Assert.Contains("\"Iași\"", stored, StringComparison.Ordinal); // un document json, cu literele ca atare
        Assert.Equal("Iași", JsonDocument.Parse(stored).RootElement.GetProperty("depot").GetString());

        await settings.DeleteAsync();
        Assert.Equal(0, await database.QueryAsync(db => db.Settings.CountAsync()));
    }

    [Fact]
    public async Task RoadCacheKeepsWhatTheServerAnswered()
    {
        var cache = new DbRoadCache(database.Context);
        string[] keys = ["a", "b"];
        await cache.SaveDistancesAsync(keys, [new("b", "a", 12.5, 15), new("a", "b", 12.4, 14)]);
        await cache.SaveDistancesAsync(keys, [new("a", "b", 10, 11)]); // înlocuiește tot ce era între cheile astea

        Assert.Equal([new RoadDistance("a", "b", 10, 11)], await cache.DistancesAsync(["a", "b", "c"]));

        var route = new RoadRoute([new Point(44.4268, 26.1025), new Point(45.6427, 25.5887)], 171.5, 160);
        await cache.SaveRouteAsync("drum", route, At("2026-11-18 10:00:00"));
        await cache.SaveRouteAsync("drum", route with { Km = 170 }, At("2026-11-18 11:00:00"));

        var found = await cache.RouteAsync("drum");
        Assert.Equal(route.Coords, found!.Coords);
        Assert.Equal((170.0, 160.0), (found.Km, found.Minutes));
        Assert.Null(await cache.RouteAsync("alt-drum"));
    }

    [Fact]
    public async Task RoadCacheCanReplaceAnOverlappingMatrixConcurrently()
    {
        string[] keys = ["a", "b"];
        RoadDistance[] fromA = [new("a", "b", 12.4, 14)];
        RoadDistance[] fromB = [new("b", "a", 12.5, 15)];

        // două cereri deodată, fiecare cu contextul ei
        await using (var first = database.Contexts.CreateDbContext())
        await using (var second = database.Contexts.CreateDbContext())
        {
            await Task.WhenAll(new DbRoadCache(first).SaveDistancesAsync(keys, fromA), new DbRoadCache(second).SaveDistancesAsync(keys, fromB));
        }

        var distance = Assert.Single(await new DbRoadCache(database.Context).DistancesAsync(keys));
        Assert.Contains(distance, fromA.Concat(fromB));
    }

    [Fact]
    public async Task ArrivalsComeBackWithTheirLinesThroughEveryStep()
    {
        var arrivals = new DbArrivalRepository(database.Context);
        var announced = Arrival.Announce(
            "AVZ-1", "Furnizor SRL", "12345678", At("2026-11-18 09:00:00"), 30, null, null,
            [new ArrivalLine("P-2", "Produs doi", "buc", 10), new ArrivalLine("P-1", "Produs unu", "kg", 5.5m)],
            At("2026-11-17 15:00:00"));

        var saved = await arrivals.SaveAsync(announced);
        Assert.NotNull(saved.Id);
        Assert.Equal(announced.Lines, saved.Lines);
        Assert.Equal(announced with { Id = saved.Id, Lines = saved.Lines }, saved);

        var unloading = await arrivals.SaveAsync(saved.CheckIn("b 12 abc", At("2026-11-18 09:05:00")).DockAt(2, At("2026-11-18 09:10:00")));
        Assert.Equal(unloading, await arrivals.UnloadingAtAsync(2) is { } atDock ? atDock with { Lines = unloading.Lines } : null);
        Assert.Null(await arrivals.UnloadingAtAsync(1));

        var received = await arrivals.SaveAsync(unloading.Receive(
            new Dictionary<string, LineCount> { ["P-2"] = new(8, 1), ["P-1"] = new(5.5m, 0) },
            At("2026-11-18 10:00:00")));
        Assert.Equal([new ArrivalLine("P-2", "Produs doi", "buc", 10, 8, 1), new ArrivalLine("P-1", "Produs unu", "kg", 5.5m, 5.5m, 0)], received.Lines);
        Assert.Equal(2, await database.QueryAsync(db => db.ArrivalLines.CountAsync()));
        Assert.Equal([saved.Id], (await arrivals.WithOpenIssuesAsync()).Select(a => a.Id));

        var resolved = await arrivals.SaveAsync(received.Resolve("Diferență acceptată", At("2026-11-18 11:00:00")));
        Assert.Empty(await arrivals.WithOpenIssuesAsync());
        Assert.Equal((ArrivalStatus.Received, "B 12 ABC", "Diferență acceptată"), (resolved.Status, resolved.Plate, resolved.Resolution));
        Assert.Equal(["AVZ-1"], (await arrivals.OfDayAsync(Day)).Select(a => a.Number));
        Assert.Empty(await arrivals.OfDayAsync(Day.AddDays(1)));
        Assert.Equal(saved.Id, (await arrivals.FindByNumberAsync("AVZ-1"))?.Id);
    }

    [Fact]
    public async Task StockFollowsTheMovesAndWhatReachesZeroDisappears()
    {
        var warehouse = new DbWarehouseRepository(database.Context);
        foreach (var location in new[] { Location.Receiving(), Location.Rack("B", 1, 1), Location.Rack("A", 2, 1), Location.Rack("A", 1, 2) })
        {
            await warehouse.SaveLocationAsync(location);
        }
        await warehouse.SaveLocationAsync(Location.Rack("A", 2, 1).Block("Raft rupt"));

        Assert.Equal(["A-01-2", "A-02-1", "B-01-1", "RECEPTIE"], (await warehouse.LocationsAsync()).Select(l => l.Code));
        Assert.Equal("Raft rupt", (await warehouse.LocationAsync("A-02-1"))?.BlockedReason);

        StockMove Move(string at, MoveKind kind, decimal quantity, string? from, string? to) =>
            new(At($"2026-11-18 {at}"), kind, "SKU-1", "Produs", "buc", quantity, from, to, "AVZ-1", "Ana Test");
        await warehouse.RecordAsync(Move("10:00:00", MoveKind.Receipt, 10, null, "RECEPTIE"));
        await warehouse.RecordAsync(Move("10:30:00", MoveKind.Putaway, 3.3335m, "RECEPTIE", "A-01-2"));
        Assert.Equal([("A-01-2", 3.334m), ("RECEPTIE", 6.667m)], (await warehouse.StockAsync()).Select(i => (i.Location, i.Quantity)));

        await warehouse.RecordAsync(Move("11:00:00", MoveKind.Putaway, 6.667m, "RECEPTIE", "B-01-1"));
        Assert.Empty(await warehouse.StockAtAsync("RECEPTIE")); // ajuns la zero: nu mai e în stoc
        // marfa își păstrează ora recepției (10:00), nu pe a depozitării (10:30, 11:00)
        Assert.Equal([("A-01-2", At("2026-11-18 10:00:00")), ("B-01-1", At("2026-11-18 10:00:00"))], (await warehouse.StockOfAsync("SKU-1")).Select(i => (i.Location, i.Since)));

        Assert.True(await warehouse.HasReceiptAsync("AVZ-1", "SKU-1"));
        Assert.False(await warehouse.HasReceiptAsync("AVZ-2", "SKU-1"));
        Assert.Equal([10.0m], (await warehouse.ReceiptsBetweenAsync(At("2026-11-18 09:00:00"), At("2026-11-18 10:00:00"))).Select(m => m.Quantity));
        Assert.Empty(await warehouse.ReceiptsBetweenAsync(At("2026-11-18 10:00:00"), At("2026-11-18 12:00:00")));
        Assert.Equal(["11:00", "10:30", "10:00"], (await warehouse.MovesOnAsync(Day)).Select(m => m.At.ToString("HH:mm", CultureInfo.InvariantCulture))); // cele mai noi întâi
        Assert.Empty(await warehouse.MovesOnAsync(Day.AddDays(1)));
    }

    [Fact]
    public async Task PicksComeBackWithTheirLinesAndReserveStockWhileOpen()
    {
        var picks = new DbPickRepository(database.Context);
        var at = At("2026-11-18 12:00:00");
        var open = await picks.SaveAsync(Pick.Prepare("CMD-1", "Client SRL", [new PickLine("SKU-1", "Produs", "buc", 3, "A-01-2"), new PickLine("SKU-2", "Lipsă", "buc", 2, null)], at));

        Assert.NotNull(open.Id);
        Assert.Equal((PickStatus.Open, 2), (open.Status, open.Lines.Count));
        Assert.Equal(new Dictionary<(string, string), decimal> { [("A-01-2", "SKU-1")] = 3 }, await picks.ReservedAsync());

        var picked = await picks.SaveAsync(open.Collect(new Dictionary<int, decimal> { [0] = 2.5m }, "Ion", at.AddHours(1)));
        Assert.Equal([2.5m, 0.0m], picked.Lines.Select(l => l.Picked));
        Assert.Equal((PickStatus.Picked, "Ion", at.AddHours(1)), (picked.Status, picked.Picker, picked.PickedAt));
        Assert.Empty(await picks.ReservedAsync()); // culeasă: nu mai ține stocul
        Assert.Equal(2, await database.QueryAsync(db => db.PickLines.CountAsync()));

        await picks.SaveAsync(picked.Load(at.AddHours(2)));
        Assert.Equal([open.Id], (await picks.WithStatusAsync(PickStatus.Loaded)).Select(p => p.Id));
        Assert.Empty(await picks.WithStatusAsync(PickStatus.Open));
        Assert.Equal(["CMD-1"], (await picks.ForOrdersAsync(["CMD-1", "CMD-2"])).Keys);
        Assert.Equal(open.Id, (await picks.ForOrderAsync("CMD-1"))?.Id);
        Assert.Null(await picks.FindAsync(open.Id.Value + 1));
    }

    [Fact]
    public async Task LoadsOfADayAreKeyedByLoad()
    {
        var loads = new DbLoadRepository(database.Context);
        await loads.SaveAsync(new Loaded(Day, "v1", "Mașina B 01 LOG", 4, 9, At("2026-11-18 17:30:00"), "Ana Test"));
        await loads.SaveAsync(new Loaded(Day, "curier", "Curier", 2, 3, At("2026-11-18 17:45:00"), "Ana Test"));
        await loads.SaveAsync(new Loaded(Day.AddDays(1), "v1", "Mașina B 01 LOG", 1, 1, At("2026-11-19 17:30:00"), "Ana Test"));

        var found = await loads.OnAsync(Day);

        Assert.Equal(["v1", "curier"], found.Keys);
        Assert.Equal(new Loaded(Day, "v1", "Mașina B 01 LOG", 4, 9, At("2026-11-18 17:30:00"), "Ana Test"), found["v1"]); // nu cea de a doua zi
        Assert.Equal(new Loaded(Day, "curier", "Curier", 2, 3, At("2026-11-18 17:45:00"), "Ana Test"), found["curier"]);
    }

    [Fact]
    public async Task ContainersComeBackWithTheirEventsAndTheChosenSources()
    {
        var containers = new DbContainerRepository(database.Context);
        var at = At("2026-11-18 17:00:00");
        var added = await containers.SaveAsync(TrackedContainer.New(ContainerNumber.Parse("MRSU6859427"), "Ana Test", at));
        var track = new ContainerTrack(
            new ShippingLine("MAEU", "Maersk"),
            new Port("INMUN", "Mundra", new Point(22.839, 69.727)),
            new Port("ROCND", "Constanța", new Point(44.17, 28.65)),
            At("2026-12-02 08:00:00"),
            null,
            [
                new(At("2026-10-22 09:30:00"), ContainerEventKind.Loaded, true, new Port("INMUN", "Mundra", new Point(22.839, 69.727)), new Vessel("ONE APUS", "9496631"), "612W", "Loaded on vessel"),
                new(At("2026-10-20 06:45:00"), ContainerEventKind.GateIn, true, new Port("INMUN", "Mundra"), null, null, "Gate in full"),
                new(At("2026-12-02 08:00:00"), ContainerEventKind.Arrived, false, new Port("ROCND", "Constanța"), new Vessel("CONTSHIP ART", null), "647N", "Vessel arrival"),
            ]);
        var answered = await containers.SaveAsync(added.Answered(SourceAnswer.Found(track, at.AddHours(12)), "traqo", at));
        await containers.ReplaceEventsAsync(answered.Id!.Value, track.Events);
        await containers.ReplaceEventsAsync(answered.Id.Value, track.Events); // a doua oară: înlocuite, nu adăugate

        Assert.Equal(answered, await containers.FindAsync(ContainerNumber.Parse("MRSU6859427")));
        Assert.Equal(track.Events.OrderBy(e => e.At), (await containers.EventsAsync([answered.Id.Value, 99]))[answered.Id.Value]); // în ordinea orelor
        Assert.Equal(1, await containers.TakenSinceAsync("traqo", at));
        Assert.Equal(0, await containers.TakenSinceAsync("traqo", at.AddMinutes(1)));
        Assert.Empty(await containers.DueAsync(at.AddHours(11))); // sursa a cerut 12 ore
        Assert.Equal([answered.Id], (await containers.DueAsync(at.AddHours(12))).Select(c => c.Id));
        await Assert.ThrowsAsync<ConcurrentChangeException>(() => containers.SaveAsync(added with { Active = false })); // peste versiunea veche

        var settings = new DbContainerSettings(database.Context);
        Assert.Equal(ContainerSettings.None, await settings.LoadAsync());
        await settings.SaveAsync(new ContainerSettings([new SourceChoice("traqo", 4), new SourceChoice("shipsgo", null)]));
        Assert.Equal([new SourceChoice("traqo", 4), new SourceChoice("shipsgo", null)], (await settings.LoadAsync()).Sources);
    }

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, CultureInfo.InvariantCulture));
}
