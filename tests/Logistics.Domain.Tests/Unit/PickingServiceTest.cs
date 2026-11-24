using System.Globalization;
using System.Text.Json;
using Logistics.Domain.History;
using Logistics.Domain.Orders;
using Logistics.Domain.Settings;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Products;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Culegerea, în memorie: de pe ce rafturi se ia (cel mai vechi stoc întâi, fără rafturile
/// blocate, fără ce e promis altor liste), ce lipsește, ce comenzi așteaptă listă, apoi
/// culegerea în zona de expediere și ieșirea din depozit la încărcare.
/// </summary>
public sealed class PickingServiceTest : IAsyncLifetime
{
    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0);

    private readonly InMemoryWarehouse warehouse = new();
    private readonly InMemoryPicks picks = new();
    private readonly InMemoryHistory history = new();
    private readonly InMemoryProducts products = new();
    private readonly InMemorySettings settings = new();
    private readonly InMemoryOrders orders = new(
    [
        OrderRow("CMD-1", "2026-11-17 09:00:00", ("SKU-1", 5)),                // mai veche de 2 zile
        OrderRow("CMD-2", "2026-11-19 09:00:00", ("SKU-1", 60), ("SKU-2", 4)),
        OrderRow("CMD-3", "2026-11-19 10:00:00"),                              // fără coduri de produs
        OrderRow("CMD-4", "2026-11-20 08:00:00", ("SKU-1", 40)),
    ]);

    public async ValueTask InitializeAsync()
    {
        foreach (var location in (Location[])[Location.Receiving(), Location.Dispatch(), Location.Rack("A", 1, 1), Location.Rack("A", 2, 1), Location.Rack("B", 1, 1)])
        {
            await warehouse.SaveLocationAsync(location);
        }
        await Shelve("SKU-1", 30, "A-01-1", new DateTime(2026, 11, 16, 10, 0, 0)); // cel mai vechi
        await Shelve("SKU-1", 50, "A-02-1", new DateTime(2026, 11, 18, 10, 0, 0));
        await Shelve("SKU-1", 70, "B-01-1", new DateTime(2026, 11, 15, 10, 0, 0)); // și mai vechi, dar raftul se blochează
        await warehouse.SaveLocationAsync((await warehouse.LocationAsync("B-01-1"))!.Block("Inventar în curs"));
        await ReceiveOnly("SKU-1", 500);                                           // în recepție: încă nu e pe raft
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task TheListTakesTheOldestStockFromFreeRacksAndShowsWhatIsMissing()
    {
        var pick = await Service().PrepareAsync(await Order("CMD-2"));

        Assert.Equal(((int?)1, PickStatus.Open, "Client CMD-2"), (pick.Id, pick.Status, pick.Client));
        Assert.Equal(
        [
            ("SKU-1", "A-01-1", 30m),
            ("SKU-1", "A-02-1", 30m),
            ("SKU-2", null, 4m), // niciun stoc: lipsă
        ], Lines(pick.Lines));
        Assert.True(pick.IsShort);
        Assert.Equal("BUC", pick.Lines[0].Unit); // unitatea din stoc
    }

    [Fact]
    public async Task WhatIsPromisedToAnotherListIsNotGivenAgain()
    {
        await Service().PrepareAsync(await Order("CMD-2"));
        var second = await Service().PrepareAsync(await Order("CMD-4"));

        Assert.Equal([("SKU-1", "A-02-1", 20m), ("SKU-1", null, 20m)], Lines(second.Lines)); // pe A-02-1 mai sunt 20 nepromise

        await Service().PickAsync(1);
        Assert.Equal([KeyValuePair.Create(("A-02-1", "SKU-1"), 20m)], await picks.ReservedAsync()); // după culegere, doar ce e încă de cules e promis
    }

    [Fact]
    public async Task PendingOrdersAreTheRecentOnesWithProductsAndNoList()
    {
        var service = Service();
        Assert.Equal(["CMD-2", "CMD-4"], (await service.PendingAsync()).Select(o => o.Number));

        Assert.Equal(2, await service.PrepareAllAsync());
        Assert.Empty(await service.PendingAsync());
        Assert.Equal(0, await service.PrepareAllAsync()); // a doua oară: nimic

        await Refused("are deja listă", async () => await service.PrepareAsync(await Order("CMD-2")));
        await Refused("nu are produse", async () => await service.PrepareAsync(await Order("CMD-3")));
    }

    [Fact]
    public async Task PickingMovesTheGoodsToDispatchAndLoadingTakesThemOut()
    {
        var service = Service();
        await service.PrepareAsync(await Order("CMD-2"));

        var picked = await service.PickAsync(1, new Dictionary<int, decimal> { [1] = 25 }); // de pe A-02-1 s-au luat doar 25 din 30
        Assert.Equal((PickStatus.Picked, "Ana Test", "12:00"), (picked.Status, picked.Picker, picked.PickedAt?.ToString("HH:mm", CultureInfo.InvariantCulture)));
        Assert.Equal([30m, 25m, 0m], picked.Lines.Select(l => l.Picked));
        Assert.Empty(await warehouse.StockAtAsync("A-01-1")); // raftul s-a golit
        Assert.Equal(25m, (await warehouse.StockAtAsync("A-02-1"))[0].Quantity);
        Assert.Equal(55m, await QuantityAt(Location.DispatchCode));

        var loaded = await service.LoadAsync(1);
        Assert.Equal((PickStatus.Loaded, "12:00"), (loaded.Status, loaded.LoadedAt?.ToString("HH:mm", CultureInfo.InvariantCulture)));
        Assert.Empty(await warehouse.StockAtAsync(Location.DispatchCode)); // a plecat din depozit

        var moves = (await warehouse.MovesOnAsync(DateOnly.FromDateTime(Now))).Reverse().ToList();
        Assert.Equal(
        [
            (MoveKind.Pick, "A-01-1", Location.DispatchCode, 30m),
            (MoveKind.Pick, "A-02-1", Location.DispatchCode, 25m),
            (MoveKind.Dispatch, Location.DispatchCode, null, 30m),
            (MoveKind.Dispatch, Location.DispatchCode, null, 25m),
        ], moves.Select(m => (m.Kind, m.From, m.To, m.Quantity)));
        Assert.Equal(("CMD-2", "Ana Test"), (moves[0].Reference, moves[0].UserName));

        Assert.Equal(
        [
            (HistoryAction.PickDone, "CMD-2", "2 produse culese · lipsă: Tricouri, Prosoape"),
            (HistoryAction.PickLoaded, "CMD-2", "Client CMD-2"),
        ], history.All.Select(e => (e.Action, e.Subject, e.Description())));
    }

    [Fact]
    public async Task EachStepOnlyFromTheStepBefore()
    {
        var service = Service();
        await service.PrepareAsync(await Order("CMD-2"));

        await Refused("se încarcă doar după culegere", () => service.LoadAsync(1));
        await Refused("se culeg între 0 și 30", () => service.PickAsync(1, new Dictionary<int, decimal> { [0] = 31 }));
        await Refused("se culeg între 0 și 30", () => service.PickAsync(1, new Dictionary<int, decimal> { [0] = -1 }));
        await Refused("cel mult 3 zecimale", () => service.PickAsync(1, new Dictionary<int, decimal> { [0] = 2.0001m }));
        await Refused("Nu există lista de culegere 9", () => service.PickAsync(9));

        await service.PickAsync(1);
        await Refused("nu mai e de cules", () => service.PickAsync(1));
        await service.LoadAsync(1);
        await Refused("se încarcă doar după culegere", () => service.LoadAsync(1));
    }

    [Fact]
    public async Task MissingGoodsAreLookedForAgainOnceTheyArrive()
    {
        var service = Service();
        await service.PrepareAsync(await Order("CMD-2")); // Prosoape: 4 lipsă
        await Refused("Încă nu e stoc liber pentru: Prosoape.", () => service.RefillAsync(1));
        Assert.Empty(await service.RefillableAsync());

        await Shelve("SKU-2", 3, "A-02-1", new DateTime(2026, 11, 20, 11, 0, 0));
        Assert.Equal(["CMD-2"], (await service.RefillableAsync()).Select(p => p.OrderNumber));
        var pick = await service.RefillAsync(1);
        Assert.Equal([("SKU-1", "A-01-1", 30m), ("SKU-1", "A-02-1", 30m), ("SKU-2", "A-02-1", 3m), ("SKU-2", null, 1m)], Lines(pick.Lines));
        Assert.Equal((PickStatus.Open, true), (pick.Status, pick.IsShort));

        await Shelve("SKU-2", 5, "A-01-1", new DateTime(2026, 11, 20, 11, 30, 0));
        pick = await service.RefillAsync(1);
        Assert.Equal([("SKU-1", "A-01-1", 30m), ("SKU-1", "A-02-1", 30m), ("SKU-2", "A-02-1", 3m), ("SKU-2", "A-01-1", 1m)], Lines(pick.Lines));
        Assert.False(pick.IsShort);
        await Refused("Comanda CMD-2 nu are lipsuri.", () => service.RefillAsync(1));

        Assert.Equal(
            ["Încă lipsă: Prosoape", "Toată din stoc"],
            history.All.Where(e => e.Action == HistoryAction.PickRefilled).Select(e => e.Description()));
    }

    [Fact]
    public async Task ARefillAddsToTheRackAlreadyOnTheListAndOnlyWhileItIsToBePicked()
    {
        var service = Service();
        await service.PrepareAllAsync(); // CMD-4: 20 de pe A-02-1, 20 lipsă
        await Shelve("SKU-1", 50, "A-02-1", new DateTime(2026, 11, 20, 11, 0, 0));

        Assert.Equal(1, await service.RefillAllAsync());
        Assert.Equal([("SKU-1", "A-02-1", 40m)], Lines((await picks.FindAsync(2))!.Lines)); // același raft: un singur rând
        Assert.Equal(0, await service.RefillAllAsync()); // nimic de completat

        await service.PickAsync(1);
        await Refused("Comanda CMD-2 e „La expediere”: nu se mai completează.", () => service.RefillAsync(1));
    }

    [Fact]
    public async Task NothingMovesWhenTheShelfNoLongerHasTheGoods()
    {
        var service = Service();
        await service.PrepareAsync(await Order("CMD-2"));
        // cineva a luat de pe A-02-1 între timp (de exemplu o corectură de inventar)
        await warehouse.RecordAsync(new StockMove(RomanianClock.At(Now), MoveKind.Dispatch, "SKU-1", "Tricouri", "BUC", 40, "A-02-1", null, "INV-1", "Ana Test"));

        await Refused("Pe A-02-1 sunt doar 10 BUC de Tricouri", () => service.PickAsync(1));
        Assert.Equal(30m, (await warehouse.StockAtAsync("A-01-1"))[0].Quantity); // nimic mutat de pe celelalte rafturi
        Assert.Equal(PickStatus.Open, (await picks.FindAsync(1))?.Status);
        Assert.Empty(history.All);
    }

    [Fact]
    public async Task AfterAPartialPickTheNextListStillTakesTheOldestFirst()
    {
        var service = Service();
        await service.PrepareAsync(await Order("CMD-1")); // 5 de pe A-01-1, marfa cea mai veche (16.11)
        await service.PickAsync(1);                       // pe A-01-1 rămân 25, tot din 16.11

        var next = await service.PrepareAsync(await Order("CMD-4")); // 40
        Assert.Equal([("SKU-1", "A-01-1", 25m), ("SKU-1", "A-02-1", 15m)], Lines(next.Lines));
    }

    [Fact]
    public async Task AListChangedSinceItWasSeenIsNotPicked()
    {
        var service = Service();
        var seen = await service.PrepareAsync(await Order("CMD-2")); // Prosoape: 4 lipsă
        await Shelve("SKU-2", 3, "A-02-1", new DateTime(2026, 11, 20, 11, 0, 0));
        await service.RefillAsync(1); // între timp, altcineva o completează: rândurile se schimbă

        var refused = await Assert.ThrowsAsync<ConcurrentChangeException>(() => service.PickAsync(1, new Dictionary<int, decimal> { [2] = 3 }, seen.Version));
        Assert.Contains("Lista de culegere a comenzii CMD-2 s-a schimbat între timp", refused.Message, StringComparison.Ordinal);
        Assert.Equal(0m, await QuantityAt(Location.DispatchCode)); // nimic mutat
        Assert.Equal(PickStatus.Open, (await picks.FindAsync(1))?.Status);

        var current = (await picks.FindAsync(1))!; // pe lista de acum, merge
        Assert.Equal(PickStatus.Picked, (await service.PickAsync(1, null, current.Version)).Status);
    }

    [Fact]
    public async Task EveryStepHoldsTheStockOfItsProducts()
    {
        var service = Service();
        await service.PrepareAsync(await Order("CMD-2"));
        await service.PickAsync(1);
        await service.LoadAsync(1);

        Assert.Equal(["SKU-1,SKU-2", "SKU-1,SKU-2", "SKU-1,SKU-2"], warehouse.Locks.Select(l => string.Join(",", l)));
    }

    [Fact]
    public async Task TheListTakesWhatExpiresFirstAndNeverExpiredGoods()
    {
        // azi e 20.11.2026: pe A-01-1, un lot expirat ieri și unul care expiră în ianuarie; pe A-02-1, unul din decembrie
        await ShelveLot("SKU-2", 3, "A-01-1", new DateTime(2026, 11, 1, 10, 0, 0), "L-OLD", new DateOnly(2026, 11, 19));
        await ShelveLot("SKU-2", 10, "A-01-1", new DateTime(2026, 11, 10, 10, 0, 0), "L-JAN", new DateOnly(2027, 1, 31));
        await ShelveLot("SKU-2", 10, "A-02-1", new DateTime(2026, 11, 18, 10, 0, 0), "L-DEC", new DateOnly(2026, 12, 15));

        var pick = await Service().PrepareAsync(await Order("CMD-2"));
        Assert.Contains(("SKU-2", "A-02-1", 4m), Lines(pick.Lines)); // ce expiră primul, nu marfa mai veche de pe A-01-1
        await Service().PickAsync(1);
        Assert.Equal([("L-DEC", 4m)], (await warehouse.LotsOfAsync("SKU-2")).Where(l => l.Location == Location.DispatchCode).Select(l => (l.Batch, l.Quantity)));
        Assert.Equal(
            [("A-02-1", "L-DEC", 4m)],
            (await warehouse.MovesOnAsync(new DateOnly(2026, 11, 20))).Where(m => m.Kind == MoveKind.Pick && m.ProductCode == "SKU-2").Select(m => (m.From, m.Batch, m.Quantity)));

        // de pe A-01-1 se culege doar marfă neexpirată: întâi L-JAN, iar L-OLD rămâne
        var fresh = new DateOnly(2026, 11, 20);
        await warehouse.RecordAsync(new StockMove(RomanianClock.At(Now), MoveKind.Pick, "SKU-2", ProductName("SKU-2"), "BUC", 5, "A-01-1", Location.DispatchCode, "CMD-9", "Ana Test") { FreshOn = fresh });
        Assert.Equal([("L-OLD", 3m), ("L-JAN", 5m)], (await warehouse.LotsOfAsync("SKU-2")).Where(l => l.Location == "A-01-1").Select(l => (l.Batch, l.Quantity)));
        var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(() => warehouse.RecordAsync(
            new StockMove(RomanianClock.At(Now), MoveKind.Pick, "SKU-2", ProductName("SKU-2"), "BUC", 6, "A-01-1", Location.DispatchCode, "CMD-9", "Ana Test") { FreshOn = fresh }));
        Assert.Equal($"Pe A-01-1 sunt doar 5 BUC de {ProductName("SKU-2")} neexpirate: nu se pot scoate 6.", refused.Message);

        // o mutare ia întâi ce expiră (și ce a expirat), cu lotul lui
        await warehouse.RecordAsync(new StockMove(RomanianClock.At(Now), MoveKind.Relocate, "SKU-2", ProductName("SKU-2"), "BUC", 4, "A-01-1", "A-02-1", "", "Ana Test"));
        Assert.Equal(
            [("A-01-1", "L-JAN", 4m), ("A-02-1", "L-OLD", 3m), ("A-02-1", "L-DEC", 6m), ("A-02-1", "L-JAN", 1m)],
            (await warehouse.LotsOfAsync("SKU-2")).Where(l => l.Location != Location.DispatchCode).Select(l => (l.Location, l.Batch, l.Quantity)).OrderBy(l => l.Location).ThenBy(l => l.Batch == "L-OLD" ? 0 : l.Batch == "L-DEC" ? 1 : 2));
        Assert.Equal(new DateOnly(2026, 11, 19), (await warehouse.StockAtAsync("A-02-1")).Single(i => i.ProductCode == "SKU-2").Expires); // prima expirare
    }

    /// <param name="lists">Listele (implicit cele ale testului; altele, ca o comandă să primească încă o listă).</param>
    private PickingService Service(InMemoryPicks? lists = null)
    {
        var clock = TestClock.At(Now);
        var user = new FixedUser(new Actor(7, "Ana Test"));
        var rotation = new RotationPolicy(products, new SettingsStore(settings), new InMemoryLayouts());

        return new PickingService(warehouse, lists ?? picks, orders, rotation, new InMemoryUnitOfWork(), new HistoryLog(history, clock, user), clock, user);
    }

    [Fact]
    public async Task EachProductIsTakenAfterItsOwnRotationRule()
    {
        // SKU-1: 30 pe A-01-1 (16.11), 50 pe A-02-1 (18.11), B-01-1 blocat; CMD-4 cere 40
        async Task<List<(string, string?, decimal)>> Taken() => Lines((await Service(new InMemoryPicks()).PrepareAsync(await Order("CMD-4"))).Lines);
        Task Rule(string? rotation) => products.SaveAsync([new ProductSheet("SKU-1", "Tricouri", "BUC", Rotation: rotation)]);

        Assert.Equal([("SKU-1", "A-01-1", 30m), ("SKU-1", "A-02-1", 10m)], await Taken()); // FEFO (implicit): fără date, cea mai veche întâi
        await Rule("lifo");
        Assert.Equal([("SKU-1", "A-02-1", 40m)], await Taken()); // cea mai nouă
        await Rule("fewest-stops");
        Assert.Equal([("SKU-1", "A-02-1", 40m)], await Taken()); // un singur raft, cel care are tot
        await Rule("empty-first");
        Assert.Equal([("SKU-1", "A-01-1", 30m), ("SKU-1", "A-02-1", 10m)], await Taken()); // întâi raftul cu mai puțin, care se golește
        await Rule("fifo");
        Assert.Equal([("SKU-1", "A-01-1", 30m), ("SKU-1", "A-02-1", 10m)], await Taken());

        // fără regulă pe fișă: cea din Setări
        await Rule(null);
        await new SettingsStore(settings).SaveAsync(CompanySettings.Defaults() with { Rotation = StockRotation.Lifo });
        Assert.Equal([("SKU-1", "A-02-1", 40m)], await Taken());
    }

    [Fact]
    public async Task TheLotsLeaveTheRackInTheOrderOfTheRule()
    {
        // pe A-01-1: un lot vechi care expiră târziu și unul nou care expiră curând
        await ShelveLot("SKU-2", 5, "A-01-1", new DateTime(2026, 11, 1, 10, 0, 0), "L-VECHI", new DateOnly(2027, 6, 30));
        await ShelveLot("SKU-2", 5, "A-01-1", new DateTime(2026, 11, 18, 10, 0, 0), "L-NOU", new DateOnly(2026, 12, 31));
        await products.SaveAsync([new ProductSheet("SKU-2", "Prosoape", "BUC", Rotation: "fifo")]);

        var pick = await Service().PrepareAsync(await Order("CMD-2")); // 4 de SKU-2
        await Service().PickAsync(pick.Id!.Value);

        // FIFO: din lotul cel mai vechi, deși expiră mai târziu (cu FEFO ar fi plecat L-NOU)
        Assert.Equal([("L-VECHI", 4m)], (await warehouse.LotsOfAsync("SKU-2")).Where(l => l.Location == Location.DispatchCode).Select(l => (l.Batch, l.Quantity)));
        Assert.Equal(
            [("A-01-1", "L-VECHI", 4m)],
            (await warehouse.MovesOnAsync(new DateOnly(2026, 11, 20))).Where(m => m.Kind == MoveKind.Pick && m.ProductCode == "SKU-2").Select(m => (m.From, m.Batch, m.Quantity)));
    }

    private async Task<Order> Order(string number) =>
        await orders.FindAsync(number) ?? throw new InvalidOperationException($"Nu e în test: {number}");

    /// <summary>Marfa intrată în recepție și pusă pe raft la ora dată.</summary>
    private async Task Shelve(string sku, decimal quantity, string rack, DateTime at)
    {
        await ReceiveOnly(sku, quantity, at);
        await warehouse.RecordAsync(new StockMove(RomanianClock.At(at), MoveKind.Putaway, sku, ProductName(sku), "BUC", quantity, Location.ReceivingCode, rack, "AVZ-1", "Ana Test"));
    }

    /// <summary>Un lot (numărul și data expirării) intrat în recepție și pus pe raft la ora dată.</summary>
    private async Task ShelveLot(string sku, decimal quantity, string rack, DateTime at, string batch, DateOnly expires)
    {
        await warehouse.RecordAsync(new StockMove(RomanianClock.At(at), MoveKind.Receipt, sku, ProductName(sku), "BUC", quantity, null, Location.ReceivingCode, "AVZ-2", "Ana Test", batch, expires));
        await warehouse.RecordAsync(new StockMove(RomanianClock.At(at), MoveKind.Putaway, sku, ProductName(sku), "BUC", quantity, Location.ReceivingCode, rack, "", "Ana Test", batch, expires));
    }

    private Task ReceiveOnly(string sku, decimal quantity, DateTime? at = null) =>
        warehouse.RecordAsync(new StockMove(
            RomanianClock.At(at ?? new DateTime(2026, 11, 19, 10, 0, 0)), MoveKind.Receipt, sku, ProductName(sku), "BUC", quantity, null, Location.ReceivingCode, "AVZ-1", "Ana Test"));

    private async Task<decimal> QuantityAt(string location) => (await warehouse.StockAtAsync(location)).Sum(i => i.Quantity);

    private static async Task Refused(string message, Func<Task> step)
    {
        var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(step);
        Assert.Contains(message, refused.Message, StringComparison.Ordinal);
    }

    private static List<(string, string?, decimal)> Lines(IEnumerable<PickLine> lines) => [.. lines.Select(l => (l.Sku, l.Location, l.Quantity))];

    private static string ProductName(string sku) => sku switch
    {
        "SKU-1" => "Tricouri",
        "SKU-2" => "Prosoape",
        _ => sku,
    };

    /// <summary>O comandă ca din ERP, cu produsele date (cod, cantitate).</summary>
    private static Order OrderRow(string number, string receivedAt, params (string Sku, int Quantity)[] products)
    {
        object[] lines = products.Length == 0
            ? [new { name = "Servicii de montaj", qty = 1 }]
            : [.. products.Select(p => new { sku = p.Sku, name = ProductName(p.Sku), qty = p.Quantity })];

        return TestOrders.FromErp(number, receivedAt, """[{"l":60,"w":40,"h":40,"kg":7}]""", JsonSerializer.Serialize(lines));
    }
}
