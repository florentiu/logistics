using System.Globalization;
using Logistics.Domain.History;
using Logistics.Domain.Inbound;
using Logistics.Domain.Loading;
using Logistics.Domain.Orders;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Web.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Logistics.Web.Tests.Integration;

/// <summary>
/// Cazurile de utilizare ale Depozitului, ale Sosirilor și ale Încărcării, legate ca în aplicație
/// (din DI), pe PostgreSQL. Când baza cade la ultimul pas, nu rămâne nimic pe jumătate: nici
/// marfă mutată la expediere cu lista tot de cules, nici o recepție fără stoc, nici o mașină cu
/// marfa ieșită din depozit, dar neîncărcată. Pasul se poate face apoi din nou, și se face o
/// singură dată.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class AllOrNothingTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        foreach (var location in new[] { Location.Receiving(), Location.Dispatch(), Location.Rack("A", 1, 1) })
        {
            await warehouse.SaveLocationAsync(location);
        }
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task APickWhoseHistoryCannotBeWrittenMovesNoGoods()
    {
        await ShelveAsync("SKU-1", 10, "A-01-1");
        var order = await OrderWithAsync("""[{"sku":"SKU-1","name":"Tricouri din bumbac","qty":4}]""");
        await using var scope = app.Services.CreateAsyncScope();
        var picking = scope.ServiceProvider.GetRequiredService<PickingService>();
        var id = (await picking.PrepareAsync(order)).Id!.Value;

        await using (await database.RefuseInsertsAsync("history", $"NEW.action = '{HistoryAction.PickDone.Value}'"))
        {
            await Assert.ThrowsAsync<PostgresException>(() => picking.PickAsync(id));
        }

        // marfa e tot pe raft, iar lista e tot de cules
        Assert.Equal((10.0m, 0.0m), (await QuantityAtAsync("A-01-1"), await QuantityAtAsync(Location.DispatchCode)));
        Assert.Equal(0, await MovesAsync(MoveKind.Pick));
        Assert.Equal(PickStatus.Open.Value, await database.ValueAsync<string>("SELECT status FROM picks WHERE id = @id", new { id }));

        // după ce baza își revine, culegerea se face o singură dată
        await picking.PickAsync(id);
        Assert.Equal((6.0m, 4.0m), (await QuantityAtAsync("A-01-1"), await QuantityAtAsync(Location.DispatchCode)));
        Assert.Equal(1, await MovesAsync(MoveKind.Pick));
    }

    [Fact]
    public async Task AReceiptWhoseGoodsCannotEnterTheStockIsNotSaved()
    {
        var id = await UnloadingAsync("AVZ-1", ("SKU-1", 10), ("SKU-2", 5));
        await using var scope = app.Services.CreateAsyncScope();
        var inbound = scope.ServiceProvider.GetRequiredService<InboundService>();
        var counts = new Dictionary<string, LineCount> { ["SKU-1"] = new(10, 0), ["SKU-2"] = new(5, 1) };

        // primul produs intră în stoc, al doilea nu se mai poate scrie
        await using (await database.RefuseInsertsAsync("stock_moves", "NEW.product_code = 'SKU-2'"))
        {
            await Assert.ThrowsAsync<PostgresException>(() => inbound.ReceiveAsync(id, counts));
        }

        // sosirea nu e recepționată: nici stoc, nici istoric
        Assert.Equal(ArrivalStatus.Unloading, (await scope.ServiceProvider.GetRequiredService<IArrivalRepository>().FindAsync(id))!.Status);
        Assert.Equal(0, await QuantityAtAsync(Location.ReceivingCode));
        Assert.Equal(0, await HistoryAsync(HistoryAction.ArrivalReceived));

        await inbound.ReceiveAsync(id, counts);
        Assert.Equal(14, await QuantityAtAsync(Location.ReceivingCode)); // 10 + 5 - 1 deteriorat
        Assert.Equal(2, await MovesAsync(MoveKind.Receipt));
        Assert.Equal(1, await HistoryAsync(HistoryAction.ArrivalReceived));
    }

    [Fact]
    public async Task APutawayWhoseHistoryCannotBeWrittenLeavesTheGoodsInReceiving()
    {
        await ReceiveAsync("SKU-1", 10);
        await using var scope = app.Services.CreateAsyncScope();
        var warehouse = scope.ServiceProvider.GetRequiredService<WarehouseService>();

        await using (await database.RefuseInsertsAsync("history", $"NEW.action = '{HistoryAction.StockPutaway.Value}'"))
        {
            await Assert.ThrowsAsync<PostgresException>(() => warehouse.PutawayAsync("SKU-1", 10, "A-01-1"));
        }

        Assert.Equal((10.0m, 0.0m), (await QuantityAtAsync(Location.ReceivingCode), await QuantityAtAsync("A-01-1")));
        Assert.Equal(0, await MovesAsync(MoveKind.Putaway));
    }

    [Fact]
    public async Task ATruckWhoseLoadCannotBeWrittenTakesNoGoodsOut()
    {
        await ShelveAsync("SKU-1", 10, "A-01-1");
        var trip = await ReadyTrip.PrepareAsync(database, app);
        await using var scope = app.Services.CreateAsyncScope();
        var loading = scope.ServiceProvider.GetRequiredService<LoadingService>();

        // marfa ambelor comenzi iese din stoc, apoi încărcarea nu se mai poate scrie în istoric
        await using (await database.RefuseInsertsAsync("history", $"NEW.action = '{HistoryAction.LoadDone.Value}'"))
        {
            await Assert.ThrowsAsync<PostgresException>(() => loading.LoadAsync(ReadyTrip.Day, trip));
        }

        // nicio comandă n-a ieșit din depozit, iar mașina e tot de încărcat
        Assert.Equal(4.0m, await QuantityAtAsync(Location.DispatchCode));
        Assert.Equal(0, await MovesAsync(MoveKind.Dispatch));
        Assert.Equal(2, await database.ValueAsync<int>("SELECT count(*)::int FROM picks WHERE status = @status", new { status = PickStatus.Picked.Value }));
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*)::int FROM loads"));
        Assert.Equal(0, await HistoryAsync(HistoryAction.PickLoaded));

        // după ce baza își revine, mașina se încarcă o singură dată
        Assert.Equal(LoadStatus.Loaded, (await loading.LoadAsync(ReadyTrip.Day, trip)).Status);
        Assert.Equal((0.0m, 2), (await QuantityAtAsync(Location.DispatchCode), await MovesAsync(MoveKind.Dispatch)));
        Assert.Equal(1, await HistoryAsync(HistoryAction.LoadDone));
    }

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, CultureInfo.InvariantCulture));

    /// <summary>Marfă intrată în zona de recepție, fără să treacă printr-un caz de utilizare.</summary>
    private Task ReceiveAsync(string sku, decimal quantity) =>
        app.Services.GetRequiredService<IWarehouseRepository>().RecordAsync(
            new StockMove(At("2026-11-17 10:00:00"), MoveKind.Receipt, sku, "Tricouri din bumbac", "BUC", quantity, null, Location.ReceivingCode, "AVZ-0", "Ana Test"));

    private async Task ShelveAsync(string sku, decimal quantity, string rack)
    {
        await ReceiveAsync(sku, quantity);
        await app.Services.GetRequiredService<IWarehouseRepository>().RecordAsync(
            new StockMove(At("2026-11-17 11:00:00"), MoveKind.Putaway, sku, "Tricouri din bumbac", "BUC", quantity, Location.ReceivingCode, rack, "AVZ-0", "Ana Test"));
    }

    /// <summary>Cea mai nouă comandă din datele fixe, cu produsele de cules date (rândurile din ERP).</summary>
    private async Task<Order> OrderWithAsync(string lines)
    {
        await database.LoadFixtureAsync();
        var number = await database.ValueAsync<string>("SELECT number FROM orders ORDER BY received_at DESC LIMIT 1");
        await database.ExecuteAsync("UPDATE orders SET lines = @lines::json WHERE number = @number", new { number, lines });

        return await app.Services.GetRequiredService<IOrderRepository>().FindAsync(number!) ?? throw new InvalidOperationException($"Lipsește comanda {number}.");
    }

    /// <summary>Un camion la rampa 1, cu marfa avizată, gata de recepție.</summary>
    private async Task<int> UnloadingAsync(string number, params (string Sku, decimal Quantity)[] products)
    {
        var arrivals = app.Services.GetRequiredService<IArrivalRepository>();
        var announced = await arrivals.SaveAsync(Arrival.Announce(
            number, "Furnizor Test SRL", null, At("2026-11-18 16:00:00"), 60, 1, null,
            [.. products.Select(p => new ArrivalLine(p.Sku, $"Produs {p.Sku}", "BUC", p.Quantity))],
            At("2026-11-17 15:00:00")));
        var unloading = announced.CheckIn("B 1 ABC", At("2026-11-18 16:00:00")).DockAt(1, At("2026-11-18 16:05:00"));

        return (await arrivals.SaveAsync(unloading)).Id!.Value;
    }

    private Task<decimal> QuantityAtAsync(string location) =>
        database.ValueAsync<decimal>("SELECT COALESCE(SUM(quantity), 0) FROM stock WHERE location = @location", new { location });

    private Task<int> MovesAsync(MoveKind kind) =>
        database.ValueAsync<int>("SELECT count(*)::int FROM stock_moves WHERE kind = @kind", new { kind = kind.Value });

    private Task<int> HistoryAsync(HistoryAction action) =>
        database.ValueAsync<int>("SELECT count(*)::int FROM history WHERE action = @action", new { action = action.Value });
}
