using System.Globalization;
using Logistics.Domain.History;
using Logistics.Domain.Settings;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Counts;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Inventarul, în memorie: pornirea (ce era pe rafturi, rafturile blocate), numărarea, închiderea
/// (diferențele în stoc, rafturile deblocate) și anularea; cât se numără, rafturile stau pe loc.
/// </summary>
public sealed class StockCountTest : IAsyncLifetime
{
    private static readonly DateTimeOffset Received = RomanianClock.At(new DateTime(2026, 11, 18, 8, 0, 0));

    private readonly InMemoryWarehouse warehouse = new();
    private readonly InMemoryPicks picks = new();
    private readonly InMemoryStockCounts counts = new();
    private readonly InMemoryHistory history = new();
    private readonly WarehouseService stock;
    private readonly StockCountService service;

    public StockCountTest()
    {
        var clock = TestClock.At(new DateTime(2026, 11, 24, 9, 0, 0));
        var user = new FixedUser(new Actor(9, "Ana Test"));
        var log = new HistoryLog(history, clock, user);
        stock = new WarehouseService(warehouse, new InMemoryLayouts(), new InMemoryProducts(), picks, new RotationPolicy(new InMemoryProducts(), new SettingsStore(new InMemorySettings()), new InMemoryLayouts()), new InMemoryUnitOfWork(), log, clock, user);
        service = new StockCountService(counts, warehouse, picks, stock, new InMemoryUnitOfWork(), log, clock, user);
    }

    public async ValueTask InitializeAsync()
    {
        await warehouse.AddLocationsAsync([
            Location.Rack("A", 1, 1), Location.Rack("A", 1, 2), Location.Rack("A", 2, 1).Block("Grindă îndoită"), Location.Rack("B", 1, 1),
            Location.Receiving(), Location.Dispatch(),
        ]);
        await PutAsync("SKU-1", "Tricouri", 10, "A-01-1");
        await PutAsync("SKU-2", "Prosoape", 4, "A-01-1");
        await PutAsync("SKU-1", "Tricouri", 6, "B-01-1");
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task StartingNotesWhatIsOnEachRackAndBlocksIt()
    {
        var count = await service.StartAsync(["a-01-1", "A-01-2", "A-02-1"], blind: true);

        Assert.Equal(("INV-0001", CountStatus.Open, true, "Ana Test"), (count.Number, count.Status, count.Blind, count.StartedBy));
        Assert.Equal(["A-01-1", "A-01-2", "A-02-1"], count.Locations.Select(l => l.Code));
        Assert.Equal([("SKU-1", 10m), ("SKU-2", 4m)], count.Locations[0].Lines.Select(l => (l.ProductCode, l.Expected)));
        Assert.Empty(count.Locations[1].Lines);
        Assert.Equal("Grindă îndoită", count.Locations[2].PreviousBlock);
        foreach (var code in new[] { "A-01-1", "A-01-2", "A-02-1" })
        {
            Assert.Equal("Inventar INV-0001", (await warehouse.LocationAsync(code))!.BlockedReason);
        }
        Assert.Null((await warehouse.LocationAsync("B-01-1"))!.BlockedReason);
        var entry = Assert.Single(history.All, e => e.Action == HistoryAction.CountStarted);
        Assert.Equal(("INV-0001", "3 rafturi · numărătoare oarbă"), (entry.Subject, entry.Description()));
    }

    [Fact]
    public async Task WhatCannotBeCounted()
    {
        await service.StartAsync(["B-01-1"], blind: false);
        await picks.SaveAsync(Pick.Prepare("CMD-1", "Client", [new PickLine("SKU-1", "Tricouri", "BUC", 2, "A-01-1")], Received));

        var steps = new Dictionary<string, Func<Task>>
        {
            ["Alege rafturile de numărat."] = () => service.StartAsync([" "], false),
            ["Nu există locația Z-01-1."] = () => service.StartAsync(["Z-01-1"], false),
            ["Se numără doar rafturile, nu RECEPTIE."] = () => service.StartAsync(["RECEPTIE"], false),
            ["E deja la inventar raftul B-01-1."] = () => service.StartAsync(["B-01-1", "A-01-2"], false),
            ["Pe raftul A-01-1 e marfă promisă listelor de culegere"] = () => service.StartAsync(["A-01-1"], false),
        };
        foreach (var (message, step) in steps)
        {
            var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(step);
            Assert.StartsWith(message, refused.Message, StringComparison.Ordinal);
        }
        Assert.Null((await warehouse.LocationAsync("A-01-2"))!.BlockedReason); // nimic pornit pe jumătate
    }

    [Fact]
    public async Task WhileCountedARackKeepsItsGoodsAndItsBlock()
    {
        await PutAsync("SKU-3", "Șosete", 5, null);
        await service.StartAsync(["A-01-1", "A-01-2"], false);

        var steps = new Dictionary<string, Func<Task>>
        {
            ["e blocată: Inventar INV-0001"] = () => stock.PutawayAsync("SKU-3", 1, "A-01-2"),
            ["e la inventar (Inventar INV-0001): marfa rămâne pe loc"] = () => stock.RelocateAsync("SKU-1", 1, "A-01-1", "B-01-1"),
            ["se deblochează când se închide inventarul"] = () => stock.UnblockAsync("A-01-1"),
            ["se deblochează când se închide inventarul."] = () => stock.BlockAsync("A-01-2", "Altceva"),
        };
        foreach (var (message, step) in steps)
        {
            var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(step);
            Assert.Contains(message, refused.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ClosingPutsTheDifferencesInStockAndUnblocksTheRacks()
    {
        var count = await service.StartAsync(["A-01-1", "A-01-2", "A-02-1"], false);
        var id = count.Id!.Value;

        // A-01-1: 8 tricouri în loc de 10, prosoapele nu se găsesc, 3 șosete în plus
        await service.CountAsync(id, "A-01-1", [new CountedProduct("SKU-1", 8), new CountedProduct("SKU-9", 3, "Șosete", "per")]);
        await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.CloseAsync(id)); // mai sunt rafturi
        await service.CountAsync(id, "a-01-2", []); // gol
        var counted = await service.CountAsync(id, "A-02-1", []);
        Assert.Equal(3, counted.CountedLocations);
        Assert.Equal(
            [("A-01-1", "SKU-1", -2m), ("A-01-1", "SKU-2", -4m), ("A-01-1", "SKU-9", 3m)],
            counted.Differences.Select(d => (d.Location, d.Line.ProductCode, d.Line.Difference!.Value)));

        var closed = await service.CloseAsync(id);

        Assert.Equal((CountStatus.Closed, "Ana Test"), (closed.Status, closed.ClosedBy));
        var a011 = await warehouse.StockAtAsync("A-01-1");
        Assert.Equal([("SKU-1", 8m), ("SKU-9", 3m)], a011.Select(i => (i.ProductCode, i.Quantity)));
        Assert.Equal(("Șosete", "PER"), (a011[1].ProductName, a011[1].Unit));
        Assert.Equal("08:00", a011[0].Since.ToString("HH:mm", CultureInfo.InvariantCulture)); // tricourile rămase își păstrează ora
        var adjustments = (await warehouse.MovesOnAsync(new DateOnly(2026, 11, 24))).Where(m => m.Kind == MoveKind.Adjust).OrderBy(m => m.ProductCode).ToList();
        Assert.Equal(
            [("SKU-1", 2m, "A-01-1", null), ("SKU-2", 4m, "A-01-1", null), ("SKU-9", 3m, null, "A-01-1")],
            adjustments.Select(m => (m.ProductCode, m.Quantity, m.From, m.To)));
        Assert.All(adjustments, m => Assert.Equal("INV-0001", m.Reference));
        Assert.Null((await warehouse.LocationAsync("A-01-1"))!.BlockedReason);
        Assert.Equal("Grindă îndoită", (await warehouse.LocationAsync("A-02-1"))!.BlockedReason); // blocarea de dinainte
        Assert.Equal("3 rafturi · 3 ajustări", history.All.Single(e => e.Action == HistoryAction.CountClosed).Description());
        await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.CountAsync(id, "A-01-1", [])); // închis
    }

    [Fact]
    public async Task CancellingLeavesTheStockAndUnblocksTheRacks()
    {
        var count = await service.StartAsync(["A-01-1", "A-02-1"], false);
        await service.CountAsync(count.Id!.Value, "A-01-1", [new CountedProduct("SKU-1", 1)]);

        var cancelled = await service.CancelAsync(count.Id!.Value);

        Assert.Equal(CountStatus.Cancelled, cancelled.Status);
        Assert.Equal(10m, (await warehouse.StockAtAsync("A-01-1")).Single(i => i.ProductCode == "SKU-1").Quantity);
        Assert.Null((await warehouse.LocationAsync("A-01-1"))!.BlockedReason);
        Assert.Equal("Grindă îndoită", (await warehouse.LocationAsync("A-02-1"))!.BlockedReason);
        Assert.Equal(["INV-0001"], (await service.RecentAsync()).Select(c => c.Number));
        Assert.Empty(await service.OpenAsync());
    }

    [Fact]
    public async Task ACountedQuantityIsAPositiveNumberAndEachProductOnce()
    {
        var id = (await service.StartAsync(["A-01-1"], false)).Id!.Value;

        foreach (var found in new CountedProduct[][]
        {
            [new("SKU-1", -1)],
            [new("SKU-1", 1.0005m)],
            [new("SKU-1", 1), new("sku-1", 2)],
            [new(" ", 1)],
        })
        {
            await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.CountAsync(id, "A-01-1", found));
        }
        await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.CountAsync(id, "B-01-1", [])); // nu e în inventar
    }

    private async Task PutAsync(string product, string name, decimal quantity, string? location) =>
        await warehouse.RecordAsync(new StockMove(Received, MoveKind.Receipt, product, name, "BUC", quantity, null, location ?? Location.ReceivingCode, "AVZ-1", "Ana Test"));
}
