using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Infrastructure.Warehouse;
using Logistics.Web.Tests.Support;
using Npgsql;

namespace Logistics.Web.Tests.Integration;

/// <summary>
/// Unitatea de lucru pe PostgreSQL (<see cref="Logistics.Infrastructure.Data.Database"/>): repository-urile
/// dintr-o unitate scriu în aceeași tranzacție, salvată abia la sfârșit; o excepție sau o cerere
/// oprită anulează tot; o unitate din unitate care eșuează se anulează singură, iar cea mare
/// merge mai departe, chiar și după o eroare a bazei.
/// </summary>
/// <remarks>
/// Repository-urile primesc fiecare alt obiect <see cref="Logistics.Infrastructure.Data.Database"/>, ca să se
/// vadă că unitatea ține de bază și de cazul de utilizare, nu de obiect.
/// </remarks>
[Collection(DatabaseTests.Name)]
public sealed class UnitOfWorkTest(TestDatabase database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = RomanianClock.At(new DateTime(2026, 11, 18, 17, 0, 0));

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RepositoriesInAUnitWriteInOneTransactionSavedAtTheEnd()
    {
        var warehouse = new DbWarehouseRepository(database.Database);

        var seen = await database.Database.RunAsync(async () =>
        {
            await warehouse.RecordAsync(Receipt("SKU-1", 5)); // își deschide tranzacția ei: aici e a unității
            await warehouse.RecordAsync(Receipt("SKU-2", 3));

            return (
                Inside: (await warehouse.StockAtAsync(Location.ReceivingCode)).Count, // unitatea își vede scrierile
                Outside: await database.ValueAsync<int>("SELECT count(*) FROM stock_moves")); // altă conexiune: încă nimic
        });

        Assert.Equal((2, 0), seen);
        Assert.Equal(["SKU-1", "SKU-2"], await ProductsMovedAsync());
    }

    [Fact]
    public async Task AnErrorUndoesEverythingTheUnitWrote()
    {
        var warehouse = new DbWarehouseRepository(database.Database);

        await Assert.ThrowsAsync<InvalidStockMoveException>(() => database.Database.RunAsync<int>(async () =>
        {
            await warehouse.RecordAsync(Receipt("SKU-1", 5));
            throw new InvalidStockMoveException("O regulă încălcată după prima mișcare.");
        }));

        Assert.Empty(await ProductsMovedAsync());
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM stock"));
    }

    [Fact]
    public async Task AStoppedRequestSavesNothing()
    {
        var warehouse = new DbWarehouseRepository(database.Database);
        using var stop = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => database.Database.RunAsync(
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
        var warehouse = new DbWarehouseRepository(database.Database);

        await database.Database.RunAsync(async () =>
        {
            await warehouse.RecordAsync(Receipt("SKU-1", 5));
            try
            {
                await database.Database.RunAsync<int>(async () =>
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
        var picks = new DbPickRepository(database.Database);

        await database.Database.RunAsync(async () =>
        {
            await picks.SaveAsync(PickFor("CMD-1"));
            // aceeași comandă a doua oară: baza refuză (picks_order_number_unique)
            await Assert.ThrowsAsync<PostgresException>(() => database.Database.RunAsync(() => picks.SaveAsync(PickFor("CMD-1"))));
            // fără savepoint, tranzacția ar fi stricată: „current transaction is aborted”
            await picks.SaveAsync(PickFor("CMD-2"));

            return true;
        });

        Assert.Equal(
            """[{"order_number":"CMD-1"},{"order_number":"CMD-2"}]""",
            (await database.RowsAsync("SELECT order_number FROM picks ORDER BY id")).ToJsonString());
    }

    private static StockMove Receipt(string sku, decimal quantity) =>
        new(Now, MoveKind.Receipt, sku, $"Produs {sku}", "BUC", quantity, null, Location.ReceivingCode, "AVZ-1", "Ana Test");

    private static Pick PickFor(string order) =>
        Pick.Prepare(order, $"Client {order}", [new PickLine("SKU-1", "Produs SKU-1", "BUC", 1, "A-01-1")], Now);

    private async Task<List<string>> ProductsMovedAsync() =>
        [.. (await database.RowsAsync("SELECT product_code FROM stock_moves ORDER BY id")).Select(r => r!["product_code"]!.GetValue<string>())];
}
