using System.Globalization;
using Logistics.Shared;
using Logistics.Tests.Support.InMemory;
using Logistics.Warehouse;
using Logistics.Web.Modules.Warehouse.Infrastructure;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Integration;

/// <summary>
/// Ce promite <see cref="IWarehouseRepository"/> despre stoc, verificat pe ambele implementări:
/// în bază (<see cref="DbWarehouseRepository"/>) și în memorie (<see cref="InMemoryWarehouse"/>,
/// cu care se testează nucleul). Așa testele nucleului văd același depozit ca aplicația.
/// </summary>
/// <remarks>
/// Marfa își păstrează ora recepției oricât s-ar muta; dintr-o locație pleacă întâi cea mai
/// veche; locația cu marfa cea mai veche rămâne prima și după o culegere parțială (FIFO).
/// </remarks>
[Collection(DatabaseTests.Name)]
public sealed class WarehouseRepositoryContractTest(TestDatabase database) : IAsyncLifetime
{
    private const string InMemory = "în memorie";
    private const string PostgreSql = "PostgreSQL";

    public static TheoryData<string> Implementations => [InMemory, PostgreSql];

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [MemberData(nameof(Implementations))]
    public async Task GoodsKeepTheirReceiptTimeWhenTheyMove(string implementation)
    {
        var warehouse = Warehouse(implementation);
        await warehouse.RecordAsync(Receipt(10, "2026-11-17 10:00:00"));
        await warehouse.RecordAsync(Move(10, Location.ReceivingCode, "A-01-1", "2026-11-19 08:00:00"));

        var item = Assert.Single(await warehouse.StockAtAsync("A-01-1"));
        Assert.Equal((10.0m, At("2026-11-17 10:00:00")), (item.Quantity, item.Since)); // ora recepției, nu a depozitării
    }

    [Theory]
    [MemberData(nameof(Implementations))]
    public async Task FromAShelfTheOldestGoodsLeaveFirst(string implementation)
    {
        var warehouse = Warehouse(implementation);
        await ShelveAsync(warehouse, 5, "2026-11-16 10:00:00", "A-01-1");
        await ShelveAsync(warehouse, 10, "2026-11-19 10:00:00", "A-01-1");
        Assert.Equal((15.0m, At("2026-11-16 10:00:00")), Single(await warehouse.StockAtAsync("A-01-1")));

        await warehouse.RecordAsync(Move(7, "A-01-1", Location.DispatchCode, "2026-11-20 12:00:00"));

        // de pe raft au plecat cele 5 din 16.11 și 2 din 19.11; au rămas 8 din 19.11
        Assert.Equal((8.0m, At("2026-11-19 10:00:00")), Single(await warehouse.StockAtAsync("A-01-1")));
        Assert.Equal((7.0m, At("2026-11-16 10:00:00")), Single(await warehouse.StockAtAsync(Location.DispatchCode)));
    }

    [Theory]
    [MemberData(nameof(Implementations))]
    public async Task AfterAPartialPickTheOldestShelfIsStillTheFirst(string implementation)
    {
        var warehouse = Warehouse(implementation);
        await ShelveAsync(warehouse, 30, "2026-11-16 10:00:00", "A-01-1");
        await ShelveAsync(warehouse, 50, "2026-11-18 10:00:00", "A-02-1");

        await warehouse.RecordAsync(Move(10, "A-01-1", Location.DispatchCode, "2026-11-20 12:00:00"));

        Assert.Equal(
            [("A-01-1", 20m, At("2026-11-16 10:00:00")), ("A-02-1", 50m, At("2026-11-18 10:00:00"))],
            (await warehouse.StockOfAsync("SKU-1")).Where(i => i.Location != Location.DispatchCode).Select(i => (i.Location, i.Quantity, i.Since)));
    }

    [Theory]
    [MemberData(nameof(Implementations))]
    public async Task NothingLeavesAShelfThatDoesNotHaveIt(string implementation)
    {
        var warehouse = Warehouse(implementation);
        await ShelveAsync(warehouse, 10, "2026-11-16 10:00:00", "A-01-1");

        var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(() => warehouse.RecordAsync(Move(12, "A-01-1", Location.DispatchCode, "2026-11-20 12:00:00")));

        Assert.Equal("Pe A-01-1 sunt doar 10 BUC de Tricouri din bumbac: nu se pot scoate 12.", refused.Message);
        Assert.Equal((10.0m, At("2026-11-16 10:00:00")), Single(await warehouse.StockAtAsync("A-01-1")));
        Assert.Empty(await warehouse.StockAtAsync(Location.DispatchCode));
        Assert.Empty(await warehouse.MovesOnAsync(new DateOnly(2026, 11, 20)));
    }

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, CultureInfo.InvariantCulture));

    private static StockMove Receipt(decimal quantity, string at) =>
        new(At(at), MoveKind.Receipt, "SKU-1", "Tricouri din bumbac", "BUC", quantity, null, Location.ReceivingCode, "AVZ-1", "Ana Test");

    private static StockMove Move(decimal quantity, string from, string to, string at) =>
        new(At(at), to == Location.DispatchCode ? MoveKind.Pick : MoveKind.Putaway, "SKU-1", "Tricouri din bumbac", "BUC", quantity, from, to, "", "Ana Test");

    /// <summary>Marfă recepționată la ora dată și pusă pe raft o oră mai târziu.</summary>
    private static async Task ShelveAsync(IWarehouseRepository warehouse, decimal quantity, string receivedAt, string rack)
    {
        await warehouse.RecordAsync(Receipt(quantity, receivedAt));
        await warehouse.RecordAsync(Move(quantity, Location.ReceivingCode, rack, At(receivedAt).AddHours(1).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
    }

    private static (decimal Quantity, DateTimeOffset Since) Single(IReadOnlyList<StockItem> items)
    {
        var item = Assert.Single(items);

        return (item.Quantity, item.Since);
    }

    private IWarehouseRepository Warehouse(string implementation) =>
        implementation == PostgreSql ? new DbWarehouseRepository(database.Database) : new InMemoryWarehouse();
}
