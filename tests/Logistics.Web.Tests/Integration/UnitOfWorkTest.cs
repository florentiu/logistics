using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Infrastructure.Data;
using Logistics.Infrastructure.Warehouse;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Integration;

/// <summary>
/// Unitatea de lucru pe baza de test (<see cref="UnitOfWork"/>): repository-urile cererii (pe
/// același context) scriu într-o unitate în aceeași tranzacție, salvată abia la sfârșit; o
/// excepție sau o cerere oprită anulează tot; o unitate din unitate care eșuează se anulează
/// singură, iar cea mare merge mai departe, chiar și după o eroare a bazei.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class UnitOfWorkTest(TestDatabase database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = RomanianClock.At(new DateTime(2026, 11, 18, 17, 0, 0));

    private UnitOfWork? unit;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Unitatea de lucru a testului, ca a unei cereri: una, pe contextul testului.</summary>
    private UnitOfWork Unit => unit ??= new(database.Context);

    [Fact]
    public async Task RepositoriesInAUnitWriteInOneTransactionSavedAtTheEnd()
    {
        var warehouse = new DbWarehouseRepository(database.Context);

        var seen = await Unit.RunAsync(async () =>
        {
            await warehouse.RecordAsync(Receipt("SKU-1", 5)); // își deschide tranzacția ei: aici e a unității
            await warehouse.RecordAsync(Receipt("SKU-2", 3));

            return (
                Inside: (await warehouse.StockAtAsync(Location.ReceivingCode)).Count, // unitatea își vede scrierile
                Outside: await database.QueryAsync(db => db.StockMoves.CountAsync())); // altă conexiune: încă nimic
        });

        Assert.Equal((2, 0), seen);
        Assert.Equal(["SKU-1", "SKU-2"], await ProductsMovedAsync());
    }

    [Fact]
    public async Task AnErrorUndoesEverythingTheUnitWrote()
    {
        var warehouse = new DbWarehouseRepository(database.Context);

        await Assert.ThrowsAsync<InvalidStockMoveException>(() => Unit.RunAsync<int>(async () =>
        {
            await warehouse.RecordAsync(Receipt("SKU-1", 5));
            throw new InvalidStockMoveException("O regulă încălcată după prima mișcare.");
        }));

        Assert.Empty(await ProductsMovedAsync());
        Assert.Equal(0, await database.QueryAsync(db => db.Stock.CountAsync()));
    }

    [Fact]
    public async Task AStoppedRequestSavesNothing()
    {
        var warehouse = new DbWarehouseRepository(database.Context);
        using var stop = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Unit.RunAsync(
            async () =>
            {
                await warehouse.RecordAsync(Receipt("SKU-1", 5), stop.Token);
                await stop.CancelAsync(); // cel care a cerut a închis pagina
                await warehouse.RecordAsync(Receipt("SKU-2", 3), stop.Token);

                return true;
            },
            stop.Token));

        Assert.Empty(await ProductsMovedAsync());
    }

    [Fact]
    public async Task AFailedUnitInsideAnotherIsUndoneAloneEvenWhenItsErrorIsCaught()
    {
        var warehouse = new DbWarehouseRepository(database.Context);

        await Unit.RunAsync(async () =>
        {
            await warehouse.RecordAsync(Receipt("SKU-1", 5));
            try
            {
                await Unit.RunAsync<int>(async () =>
                {
                    await warehouse.RecordAsync(Receipt("SKU-2", 3));
                    throw new InvalidStockMoveException("Pasul din mijloc nu se poate face.");
                });
            }
            catch (InvalidStockMoveException)
            {
                // cine a pornit-o merge mai departe
            }
            await warehouse.RecordAsync(Receipt("SKU-3", 1));

            return true;
        });

        Assert.Equal(["SKU-1", "SKU-3"], await ProductsMovedAsync());
    }

    [Fact]
    public async Task ADatabaseErrorInAnInnerUnitDoesNotSpoilTheOuterOne()
    {
        var picks = new DbPickRepository(database.Context);

        await Unit.RunAsync(async () =>
        {
            await picks.SaveAsync(PickFor("CMD-1"));
            // aceeași comandă a doua oară: baza refuză (numărul comenzii e unic într-o listă)
            await Assert.ThrowsAsync<DbUpdateException>(() => Unit.RunAsync(() => picks.SaveAsync(PickFor("CMD-1"))));
            // fără savepoint, tranzacția ar fi stricată: „current transaction is aborted”
            await picks.SaveAsync(PickFor("CMD-2"));

            return true;
        });

        Assert.Equal(
            """[{"order_number":"CMD-1"},{"order_number":"CMD-2"}]""",
            (await database.RowsAsync(db => db.Picks.OrderBy(pick => pick.Id).Select(pick => new { pick.OrderNumber }))).ToJsonString());
    }

    private static StockMove Receipt(string sku, decimal quantity) =>
        new(Now, MoveKind.Receipt, sku, $"Produs {sku}", "BUC", quantity, null, Location.ReceivingCode, "AVZ-1", "Ana Test");

    private static Pick PickFor(string order) =>
        Pick.Prepare(order, $"Client {order}", [new PickLine("SKU-1", "Produs SKU-1", "BUC", 1, "A-01-1")], Now);

    private Task<List<string>> ProductsMovedAsync() =>
        database.QueryAsync(db => db.StockMoves.OrderBy(move => move.Id).Select(move => move.ProductCode).ToListAsync());
}
