using System.Globalization;
using Logistics.Domain.History;
using Logistics.Domain.Inbound;
using Logistics.Domain.Settings;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Stocul, în memorie: ce intră din recepție (doar marfa bună, o singură dată), unde se
/// sugerează depozitarea, ce nu se poate depozita și blocarea locațiilor.
/// </summary>
public sealed class WarehouseServiceTest : IAsyncLifetime
{
    private readonly InMemoryWarehouse warehouse = new();
    private readonly InMemoryPicks picks = new();
    private readonly InMemoryHistory history = new();
    private readonly WarehouseService service;

    public WarehouseServiceTest()
    {
        var clock = TestClock.At(new DateTime(2026, 11, 18, 12, 0, 0));
        var user = new FixedUser(new Actor(7, "Ana Test"));
        service = new WarehouseService(warehouse, new InMemoryLayouts(), new InMemoryProducts(), picks, new RotationPolicy(new InMemoryProducts(), new SettingsStore(new InMemorySettings()), new InMemoryLayouts()), new InMemoryUnitOfWork(), new HistoryLog(history, clock, user), clock, user);
    }

    public async ValueTask InitializeAsync()
    {
        await warehouse.SaveLocationAsync(Location.Rack("A", 1, 1));
        await warehouse.SaveLocationAsync(Location.Rack("A", 1, 2));
        await warehouse.SaveLocationAsync(Location.Rack("A", 2, 1));
        await warehouse.SaveLocationAsync(Location.Receiving());
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task OnlyGoodGoodsEnterTheReceivingAreaAndOnlyOnce()
    {
        var arrival = Received(("SKU-1", 96, 2), ("SKU-2", 0, 0), ("SKU-3", 5, 5));

        Assert.Equal(1, await service.ReceiveAsync(arrival));
        Assert.Equal(0, await service.ReceiveAsync(arrival)); // a doua oară: nimic
        var item = Assert.Single(await service.WaitingAsync());
        Assert.Equal(("RECEPTIE", "SKU-1", 94m, "10:50"), (item.Location, item.ProductCode, item.Quantity, item.Since.ToString("HH:mm", CultureInfo.InvariantCulture)));
        var move = Assert.Single(await warehouse.MovesOnAsync(DateOnly.FromDateTime(item.Since.DateTime)));
        Assert.Equal((MoveKind.Receipt, (string?)null, "AVZ-1", "Ana Test"), (move.Kind, move.From, move.Reference, move.UserName));
    }

    [Fact]
    public async Task ReceiptAndPutawayHoldTheStockOfTheirProducts()
    {
        await service.ReceiveAsync(Received(("SKU-1", 40, 0), ("SKU-2", 10, 0)));
        await service.PutawayAsync("SKU-2", 10, "A-01-1");

        Assert.Equal(["SKU-1,SKU-2", "SKU-2"], warehouse.Locks.Select(l => string.Join(",", l)));
    }

    [Fact]
    public async Task TheSuggestionIsWhereTheProductAlreadyIsOrTheFirstFreeRack()
    {
        await service.ReceiveAsync(Received(("SKU-1", 40, 0), ("SKU-2", 10, 0)));
        Assert.Equal("A-01-1", (await service.SuggestAsync("SKU-1"))?.Code);

        await service.PutawayAsync("SKU-1", 15, "A-01-2");
        Assert.Equal("A-01-2", (await service.SuggestAsync("SKU-1"))?.Code); // unde e deja
        Assert.Equal("A-01-1", (await service.SuggestAsync("SKU-2"))?.Code); // primul liber

        await service.BlockAsync("A-01-1", "Raft deteriorat");
        Assert.Equal("A-02-1", (await service.SuggestAsync("SKU-2"))?.Code); // nu pe unul blocat
    }

    [Fact]
    public async Task PutawayMovesFromReceivingToARackAndKeepsTheBalance()
    {
        await service.ReceiveAsync(Received(("SKU-1", 40, 0)));
        var move = await service.PutawayAsync("SKU-1", 25, "A-01-1");

        Assert.Equal((MoveKind.Putaway, "RECEPTIE", "A-01-1", 25m), (move.Kind, move.From, move.To, move.Quantity));
        Assert.Equal(("RECEPTIE", 15m), ((await service.WaitingAsync())[0].Location, (await service.WaitingAsync())[0].Quantity));
        Assert.Equal(25m, (await warehouse.StockAtAsync("A-01-1"))[0].Quantity);

        await service.PutawayAsync("SKU-1", 15, "A-01-1");
        Assert.Empty(await service.WaitingAsync()); // recepția se golește
        Assert.Equal(40m, (await warehouse.StockAtAsync("A-01-1"))[0].Quantity);

        var putaway = history.All.First(e => e.Action == HistoryAction.StockPutaway);
        Assert.Equal(("SKU-1", "Tricouri: 25 BUC → A-01-1"), (putaway.Subject, putaway.Description()));
    }

    [Fact]
    public async Task WhatCannotBePutAway()
    {
        await service.ReceiveAsync(Received(("SKU-1", 40, 0)));
        await service.BlockAsync("A-01-2", "Inventar în curs");

        var steps = new Dictionary<string, Func<Task>>
        {
            ["Nu există locația"] = () => service.PutawayAsync("SKU-1", 1, "Z-99-9"),
            ["Alege un raft"] = () => service.PutawayAsync("SKU-1", 1, "RECEPTIE"),
            ["e blocată: Inventar"] = () => service.PutawayAsync("SKU-1", 1, "A-01-2"),
            ["nu e în zona de recepție"] = () => service.PutawayAsync("SKU-9", 1, "A-01-1"),
            ["cel mult 40"] = () => service.PutawayAsync("SKU-1", 41, "A-01-1"),
            ["cel mult"] = () => service.PutawayAsync("SKU-1", 0, "A-01-1"),
            ["cel mult 3 zecimale"] = () => service.PutawayAsync("SKU-1", 1.0005m, "A-01-1"),
            ["nu se blochează"] = () => service.BlockAsync("RECEPTIE", "motiv"),
            ["Scrie de ce"] = () => service.BlockAsync("A-01-1", " "),
            ["cel mult 120 de caractere"] = () => service.BlockAsync("A-01-1", new string('a', Location.ReasonMaxLength + 1)),
            ["nu e blocată"] = () => service.UnblockAsync("A-01-1"),
        };
        foreach (var (message, step) in steps)
        {
            var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(step);
            Assert.Contains(message, refused.Message, StringComparison.Ordinal);
        }
        Assert.False((await service.UnblockAsync("A-01-2")).IsBlocked);
        Assert.Equal(MoveKind.Putaway, (await service.PutawayAsync("SKU-1", 1, "A-01-2")).Kind); // deblocată: se poate din nou
    }

    [Fact]
    public async Task GoodsMoveFromRackToRackKeepingTheirReceiptTime()
    {
        await service.ReceiveAsync(Received(("SKU-1", 40, 0))); // recepționată la 10:50
        await service.PutawayAsync("SKU-1", 30, "A-01-1");

        var move = await service.RelocateAsync("SKU-1", 10, "A-01-1", "A-02-1");

        Assert.Equal((MoveKind.Relocate, "A-01-1", "A-02-1", 10m, "Ana Test"), (move.Kind, move.From, move.To, move.Quantity, move.UserName));
        Assert.Equal(20m, (await warehouse.StockAtAsync("A-01-1"))[0].Quantity);
        var moved = (await warehouse.StockAtAsync("A-02-1"))[0];
        Assert.Equal((10m, "10:50"), (moved.Quantity, moved.Since.ToString("HH:mm", CultureInfo.InvariantCulture))); // ora recepției, nu a mutării
        Assert.Equal(["A-01-1", "A-02-1"], warehouse.LocationLocks[^1]);
        var entry = history.All.Single(e => e.Action == HistoryAction.StockRelocated);
        Assert.Equal(("SKU-1", "Tricouri: 10 BUC A-01-1 → A-02-1"), (entry.Subject, entry.Description()));
        Assert.Equal("A-02-1", (await service.SuggestAsync("SKU-1", except: "A-01-1"))?.Code); // unde e deja, în afară de raftul de plecare
    }

    [Fact]
    public async Task WhatCannotBeMoved()
    {
        await service.ReceiveAsync(Received(("SKU-1", 40, 0)));
        await service.PutawayAsync("SKU-1", 30, "A-01-1");
        await service.BlockAsync("A-01-2", "Inventar în curs");

        var steps = new Dictionary<string, Func<Task>>
        {
            ["Alege alt raft"] = () => service.RelocateAsync("SKU-1", 1, "A-01-1", "A-01-1"),
            ["Se mută doar de pe un raft"] = () => service.RelocateAsync("SKU-1", 1, "RECEPTIE", "A-02-1"),
            ["e blocată: Inventar"] = () => service.RelocateAsync("SKU-1", 1, "A-01-1", "A-01-2"),
            ["Nu există locația Z-99-9"] = () => service.RelocateAsync("SKU-1", 1, "A-01-1", "Z-99-9"),
            ["nu e pe A-01-1"] = () => service.RelocateAsync("SKU-9", 1, "A-01-1", "A-02-1"),
            ["poți muta cel mult 30 BUC"] = () => service.RelocateAsync("SKU-1", 31, "A-01-1", "A-02-1"),
            ["cel mult 3 zecimale"] = () => service.RelocateAsync("SKU-1", 1.0005m, "A-01-1", "A-02-1"),
        };
        foreach (var (message, step) in steps)
        {
            var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(step);
            Assert.Contains(message, refused.Message, StringComparison.Ordinal);
        }

        // ce e promis unei liste de culegere rămâne pe raft
        await picks.SaveAsync(Pick.Prepare("CMD-1", "Client", [new PickLine("SKU-1", "Tricouri", "BUC", 25, "A-01-1")], RomanianClock.At(new DateTime(2026, 11, 18, 12, 0, 0))));
        var promised = await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.RelocateAsync("SKU-1", 10, "A-01-1", "A-02-1"));
        Assert.Equal("Pe A-01-1 sunt 30 BUC de Tricouri, dintre care 25 promise listelor de culegere: poți muta cel mult 5 BUC.", promised.Message);
        Assert.Equal(MoveKind.Relocate, (await service.RelocateAsync("SKU-1", 5, "A-01-1", "A-02-1")).Kind);
    }

    [Fact]
    public async Task ABlockedRackCanBeEmptied()
    {
        await service.ReceiveAsync(Received(("SKU-1", 40, 0)));
        await service.PutawayAsync("SKU-1", 30, "A-01-1");
        await service.BlockAsync("A-01-1", "Grindă îndoită");

        await service.RelocateAsync("SKU-1", 30, "A-01-1", "A-02-1");

        Assert.Empty(await warehouse.StockAtAsync("A-01-1"));
        Assert.Equal(30m, (await warehouse.StockAtAsync("A-02-1"))[0].Quantity);
    }

    [Fact]
    public async Task AReceiptBringsTheBatchesOfTheGoodGoodsIntoStock()
    {
        var at = RomanianClock.At(new DateTime(2026, 11, 18, 10, 0, 0));
        var docked = Arrival.Announce("AVZ-9", "Farm SRL", null, at, 60, 1, null, [new ArrivalLine("PH-1", "Paracetamol", "CUT", 100)], at.AddDays(-1))
            .CheckIn("B 1 ABC", at)
            .DockAt(1, at.AddMinutes(5));
        LineCount Count(params LineBatch[] lots) => new(96, 2, lots);

        // marfa bună (94) pe două loturi: unul cu număr și dată, unul doar cu dată
        var arrival = docked.Receive(new Dictionary<string, LineCount> { ["PH-1"] = Count(new LineBatch(" L-1 ", new DateOnly(2027, 3, 12), 60), new LineBatch("", new DateOnly(2027, 1, 1), 34)) }, at.AddMinutes(50));
        Assert.Equal(1, await service.ReceiveAsync(arrival)); // un produs, două loturi
        Assert.Equal(
            [("", new DateOnly(2027, 1, 1), 34m), ("L-1", new DateOnly(2027, 3, 12), 60m)], // ce expiră primul, întâi
            (await warehouse.LotsOfAsync("PH-1")).Select(l => (l.Batch, l.Expires, l.Quantity)));
        Assert.Equal(new DateOnly(2027, 1, 1), (await warehouse.StockAtAsync(Location.ReceivingCode))[0].Expires);
        Assert.Equal(2, (await warehouse.MovesOnAsync(new DateOnly(2026, 11, 18))).Count(m => m.Kind == MoveKind.Receipt)); // câte o intrare pe lot

        // un singur lot fără cantitate: toată marfa bună
        Assert.Equal(94m, docked.Receive(new Dictionary<string, LineCount> { ["PH-1"] = Count(new LineBatch("L-2", null, 0)) }, at).Lines[0].Lots[0].Quantity);
        string Refused(params LineBatch[] lots) =>
            Assert.Throws<Logistics.Domain.Inbound.InvalidArrivalStepException>(() => docked.Receive(new Dictionary<string, LineCount> { ["PH-1"] = Count(lots) }, at)).Message;
        Assert.Equal("Paracetamol: loturile au 90 CUT, iar marfa bună e 94 CUT.", Refused(new LineBatch("L-1", null, 60), new LineBatch("L-2", null, 30)));
        Assert.Equal("Paracetamol: un lot n-are nici număr, nici dată de expirare.", Refused(new LineBatch(" ", null, 94)));
        Assert.Equal("Paracetamol: un lot apare de două ori.", Refused(new LineBatch("L-1", null, 47), new LineBatch("L-1", null, 47)));
        Assert.Null(docked.Receive(new Dictionary<string, LineCount> { ["PH-1"] = new(96, 2) }, at).Lines[0].Batches); // fără loturi, ca înainte
    }

    /// <summary>O sosire recepționată la 10:50, cu produsele date (cod, primit, deteriorat), din câte 100 anunțate.</summary>
    private static Arrival Received(params (string Code, decimal Received, decimal Damaged)[] counts)
    {
        var at = RomanianClock.At(new DateTime(2026, 11, 18, 10, 0, 0));

        return Arrival.Announce("AVZ-1", "Textil Prod SRL", null, at, 60, 1, null, counts.Select(c => new ArrivalLine(c.Code, "Tricouri", "BUC", 100)), at.AddDays(-1))
            .CheckIn("B 1 ABC", at)
            .DockAt(1, at.AddMinutes(5))
            .Receive(counts.ToDictionary(c => c.Code, c => new LineCount(c.Received, c.Damaged)), at.AddMinutes(50));
    }
}
