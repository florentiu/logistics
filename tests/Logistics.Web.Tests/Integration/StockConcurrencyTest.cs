using System.Data.Common;
using System.Globalization;
using Logistics.Domain.Loading;
using Logistics.Domain.Orders;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Integration;

/// <summary>
/// Depozitul cu mai mulți oameni deodată, pe baza de test, cu serviciile legate ca în aplicație
/// (fiecare pas în scope-ul lui, ca două cereri). Testul ține stocul ocupat
/// (<see cref="TestDatabase.HoldStockAsync"/>) cât pornesc doi pași, ca să stea amândoi la rând,
/// apoi le dă drumul: ordinea o hotărăște testul, nu norocul.
/// </summary>
/// <remarks>
/// Ce se verifică: aceeași listă culeasă de două ori mută marfa o dată; două liste făcute
/// deodată nu primesc aceeași marfă; aceeași marfă depozitată de două ori pleacă o dată din
/// recepție; aceeași mașină încărcată de două ori scoate marfa din depozit o dată; stocul nu
/// iese negativ (nici din aplicație, nici direct în bază).
/// </remarks>
[Collection(DatabaseTests.Name)]
public sealed class StockConcurrencyTest(TestDatabase database) : IAsyncLifetime
{
    private const string Done = "făcut";
    private const string ChangedMeanwhile = "schimbată între timp";

    private readonly TestApp app = new();
    private readonly List<AsyncServiceScope> scopes = [];

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        foreach (var location in new[] { Location.Receiving(), Location.Dispatch(), Location.Rack("A", 1, 1), Location.Rack("A", 2, 1) })
        {
            await Warehouse.SaveLocationAsync(location);
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var scope in scopes)
        {
            await scope.DisposeAsync();
        }
        await app.DisposeAsync();
    }

    private IWarehouseRepository Warehouse => app.Services.GetRequiredService<IWarehouseRepository>();

    [Fact]
    public async Task TwoPicksOfTheSameListMoveTheGoodsOnce()
    {
        await ShelveAsync("SKU-1", 10, "A-01-1");
        var order = (await OrdersAsync(4))[0];
        var id = (await Service<PickingService>().PrepareAsync(order)).Id!.Value;

        Task<string> first, second;
        await using (await database.HoldStockAsync("SKU-1"))
        {
            // dublu clic sau două tablete: amândouă citesc lista, apoi stau la rând pe stoc
            first = OutcomeAsync(() => Service<PickingService>().PickAsync(id));
            second = OutcomeAsync(() => Service<PickingService>().PickAsync(id));
            await database.WaitingForStockAsync(2);
        }

        Assert.Equal([Done, ChangedMeanwhile], (await Task.WhenAll(first, second)).Order(StringComparer.Ordinal));
        Assert.Equal((6.0m, 4.0m), (await QuantityAtAsync("A-01-1"), await QuantityAtAsync(Location.DispatchCode)));
        Assert.Equal(1, await database.QueryAsync(db => db.StockMoves.CountAsync(move => move.Kind == "pick")));
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(row => row.Action == "pick.done")));
    }

    [Fact]
    public async Task TwoListsMadeAtOnceDoNotPromiseTheSameGoods()
    {
        await ShelveAsync("SKU-1", 10, "A-01-1");
        var orders = await OrdersAsync(8, 8);

        Task<string> first, second;
        await using (await database.HoldStockAsync("SKU-1"))
        {
            first = OutcomeAsync(() => Service<PickingService>().PrepareAsync(orders[0]));
            second = OutcomeAsync(() => Service<PickingService>().PrepareAsync(orders[1]));
            await database.WaitingForStockAsync(2); // stocul se ține înainte să se vadă ce e promis
            Assert.Equal(0, await database.QueryAsync(db => db.Picks.CountAsync()));
        }

        Assert.Equal([Done, Done], await Task.WhenAll(first, second));
        // pe raft sunt 10: 8 uneia, 2 celeilalte; restul de 6 e lipsă, nu promis de două ori
        Assert.Equal(10.0m, await database.QueryAsync(db => db.PickLines.Where(line => line.Location == "A-01-1").SumAsync(line => line.Quantity)));
        Assert.Equal(6.0m, await database.QueryAsync(db => db.PickLines.Where(line => line.Location == null).SumAsync(line => line.Quantity)));
    }

    [Fact]
    public async Task TwoPutawaysOfTheSameGoodsMoveThemOnce()
    {
        await ReceiveAsync("SKU-1", 10);

        Task<string> first, second;
        await using (await database.HoldStockAsync("SKU-1"))
        {
            first = OutcomeAsync(() => Service<WarehouseService>().PutawayAsync("SKU-1", 10, "A-01-1"));
            second = OutcomeAsync(() => Service<WarehouseService>().PutawayAsync("SKU-1", 10, "A-02-1"));
            await database.WaitingForStockAsync(2);
        }

        Assert.Equal(["Produsul SKU-1 nu e în zona de recepție.", Done], (await Task.WhenAll(first, second)).Order(StringComparer.Ordinal));
        Assert.Equal(0.0m, await QuantityAtAsync(Location.ReceivingCode));
        Assert.Equal(10.0m, await QuantityAtAsync("A-01-1") + await QuantityAtAsync("A-02-1"));
    }

    [Fact]
    public async Task TwoLoadsOfTheSameTruckTakeTheGoodsOutOnce()
    {
        await ShelveAsync("SKU-1", 10, "A-01-1");
        var trip = await ReadyTrip.PrepareAsync(database, app);

        Task<string> first, second;
        await using (await database.HoldStockAsync("SKU-1"))
        {
            // dublu clic pe „Confirmă încărcarea”: amândouă văd mașina gata, apoi stau la rând pe stoc
            first = OutcomeAsync(() => Service<LoadingService>().LoadAsync(ReadyTrip.Day, trip));
            second = OutcomeAsync(() => Service<LoadingService>().LoadAsync(ReadyTrip.Day, trip));
            await database.WaitingForStockAsync(2);
        }

        // a doua citește listele din nou, după ce a așteptat: le găsește încărcate
        var outcomes = (await Task.WhenAll(first, second)).Order(StringComparer.Ordinal).ToList();
        Assert.Matches("^Comanda \\S+ e „Încărcată”: se încarcă doar după culegere\\.$", outcomes[0]);
        Assert.Equal(Done, outcomes[1]);
        Assert.Equal(0.0m, await QuantityAtAsync(Location.DispatchCode));
        Assert.Equal(2, await database.QueryAsync(db => db.StockMoves.CountAsync(move => move.Kind == "dispatch")));
        Assert.Equal(1, await database.QueryAsync(db => db.Loads.CountAsync()));
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(row => row.Action == "load.done")));
    }

    [Fact]
    public async Task TheStockNeverGoesBelowZero()
    {
        await ShelveAsync("SKU-1", 10, "A-01-1");

        var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(() => Warehouse.RecordAsync(
            new StockMove(At("2026-11-18 12:00:00"), MoveKind.Pick, "SKU-1", "Tricouri din bumbac", "BUC", 12, "A-01-1", Location.DispatchCode, "CMD-1", "Ana Test")));
        Assert.Equal("Pe A-01-1 sunt doar 10 BUC de Tricouri din bumbac: nu se pot scoate 12.", refused.Message);
        Assert.Equal((10.0m, 0.0m), (await QuantityAtAsync("A-01-1"), await QuantityAtAsync(Location.DispatchCode)));
        Assert.Equal(2, await database.QueryAsync(db => db.StockMoves.CountAsync())); // doar intrarea și depozitarea

        // și baza, sub aplicație: regula ei (cantitatea e pozitivă)
        await Assert.ThrowsAnyAsync<DbException>(() => database.ChangeAsync(db => db.Stock.Where(lot => lot.Location == "A-01-1").ExecuteUpdateAsync(set => set.SetProperty(lot => lot.Quantity, 0m))));
        Assert.Equal(10.0m, await QuantityAtAsync("A-01-1"));
    }

    [Fact]
    public async Task StockIsHeldOnlyInsideAUnitOfWorkAndOnlyUntilItEnds()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Warehouse.LockAsync(["SKU-1"]));

        await app.Services.GetRequiredService<IUnitOfWork>().RunAsync(async () =>
        {
            await Warehouse.LockAsync(["SKU-1", "SKU-2"]);

            return true;
        });

        // s-au dus la commit: alt caz de utilizare le ia pe loc
        foreach (var product in new[] { "SKU-1", "SKU-2" })
        {
            await using var held = await database.HoldStockAsync(product).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task AListSavedOverAnOlderVersionIsRefused()
    {
        var picks = app.Services.GetRequiredService<IPickRepository>();
        var made = await picks.SaveAsync(Pick.Prepare("CMD-1", "Client CMD-1", [new PickLine("SKU-1", "Tricouri din bumbac", "BUC", 4, "A-01-1")], At("2026-11-18 12:00:00")));
        var picked = await picks.SaveAsync(made.Collect(new Dictionary<int, decimal>(), "Ana Test", At("2026-11-18 12:10:00")));
        Assert.Equal((1, 2), (made.Version, picked.Version));

        await Assert.ThrowsAsync<ConcurrentChangeException>(() => picks.SaveAsync(made.Refilled(made.Lines))); // peste versiunea 1

        var saved = (await picks.FindAsync(made.Id!.Value))!;
        Assert.Equal((PickStatus.Picked, 2, 4.0m), (saved.Status, saved.Version, saved.Lines[0].Picked));
    }

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, CultureInfo.InvariantCulture));

    /// <summary>Cum s-a terminat un pas: făcut, refuzat pe date schimbate între timp, sau mesajul refuzului.</summary>
    private static async Task<string> OutcomeAsync(Func<Task> step)
    {
        try
        {
            await step();

            return Done;
        }
        catch (ConcurrentChangeException)
        {
            return ChangedMeanwhile;
        }
        catch (InvalidStockMoveException exception)
        {
            return exception.Message;
        }
    }

    /// <summary>Serviciul dintr-un scope nou, ca la o cerere nouă.</summary>
    private T Service<T>()
        where T : notnull
    {
        var scope = app.Services.CreateAsyncScope();
        scopes.Add(scope);

        return scope.ServiceProvider.GetRequiredService<T>();
    }

    private Task ReceiveAsync(string sku, decimal quantity) =>
        Warehouse.RecordAsync(new StockMove(At("2026-11-17 10:00:00"), MoveKind.Receipt, sku, "Tricouri din bumbac", "BUC", quantity, null, Location.ReceivingCode, "AVZ-0", "Ana Test"));

    private async Task ShelveAsync(string sku, decimal quantity, string rack)
    {
        await ReceiveAsync(sku, quantity);
        await Warehouse.RecordAsync(new StockMove(At("2026-11-17 11:00:00"), MoveKind.Putaway, sku, "Tricouri din bumbac", "BUC", quantity, Location.ReceivingCode, rack, "AVZ-0", "Ana Test"));
    }

    /// <summary>Cele mai noi comenzi din datele fixe, fiecare cu cantitatea dată de SKU-1 (rândurile din ERP).</summary>
    private async Task<List<Order>> OrdersAsync(params decimal[] quantities)
    {
        await database.LoadFixtureAsync();
        var numbers = await database.QueryAsync(db => db.Orders.OrderByDescending(order => order.ReceivedAt).Take(quantities.Length).Select(order => order.Number).ToListAsync());
        var orders = new List<Order>();
        foreach (var (number, quantity) in numbers.Zip(quantities))
        {
            var lines = $$"""[{"sku":"SKU-1","name":"Tricouri din bumbac","qty":{{quantity.ToString(CultureInfo.InvariantCulture)}}}]""";
            await database.ChangeAsync(db => db.Orders.Where(order => order.Number == number).ExecuteUpdateAsync(set => set.SetProperty(order => order.Lines, lines)));
            orders.Add(await app.Services.GetRequiredService<IOrderRepository>().FindAsync(number) ?? throw new InvalidOperationException($"Lipsește comanda {number}."));
        }

        return orders;
    }

    private Task<decimal> QuantityAtAsync(string location) =>
        database.QueryAsync(db => db.Stock.Where(lot => lot.Location == location).SumAsync(lot => lot.Quantity));
}
