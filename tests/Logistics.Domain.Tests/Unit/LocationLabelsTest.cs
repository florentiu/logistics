using Logistics.Domain.History;
using Logistics.Domain.Settings;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Etichetele locațiilor: toate (rafturile, apoi zonele), ale unor rânduri sau ale unor coduri,
/// cu clasa de marfă din configurația publicată, și plăcuțele rândurilor.
/// </summary>
public sealed class LocationLabelsTest : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = RomanianClock.At(new DateTime(2026, 11, 24, 9, 0, 0));

    private readonly InMemoryWarehouse warehouse = new();
    private readonly InMemoryLayouts layouts = new();
    private readonly LocationLabels labels;

    public LocationLabelsTest()
    {
        var clock = TestClock.At(Now.DateTime);
        var user = new FixedUser(new Actor(9, "Ana Test"));
        var stock = new WarehouseService(warehouse, layouts, new InMemoryProducts(), new InMemoryPicks(), new RotationPolicy(new InMemoryProducts(), new SettingsStore(new InMemorySettings()), layouts), new InMemoryUnitOfWork(), new HistoryLog(new InMemoryHistory(), clock, user), clock, user);
        labels = new LocationLabels(warehouse, stock);
    }

    public async ValueTask InitializeAsync()
    {
        await warehouse.AddLocationsAsync([
            Location.Rack("B", 1, 1), Location.Rack("A", 2, 1), Location.Rack("A", 1, 2), Location.Rack("A", 1, 1),
            Location.Receiving(), Location.Dispatch(),
        ]);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EveryLocationHasALabelWithItsCodeInTheQr()
    {
        var all = await labels.ForAsync();

        Assert.Equal(["A-01-1", "A-01-2", "A-02-1", "B-01-1", "RECEPTIE", "EXPEDIERE"], all.Select(l => l.Code));
        var first = all[0];
        Assert.Equal(("A", 1, 1, true, "A-01-1"), (first.Row, first.Column, first.Level, first.IsRack, first.Title));
        Assert.StartsWith("<svg", first.Qr, StringComparison.Ordinal);
        Assert.Equal(("Recepție", false), (all[4].Title, all[4].IsRack));
        Assert.Null(first.ClassName); // fără configurație publicată
    }

    [Fact]
    public async Task LabelsCanBeForSomeRowsOrSomeCodes()
    {
        Assert.Equal(["B-01-1"], (await labels.ForAsync(rows: ["b"])).Select(l => l.Code));
        Assert.Equal(["A-01-2", "EXPEDIERE"], (await labels.ForAsync(codes: ["expediere", " a-01-2 "])).Select(l => l.Code));
        Assert.Empty(await labels.ForAsync(codes: ["Z-01-1"]));
    }

    [Fact]
    public async Task TheClassOfTheRowIsOnItsLabelsAndOnTheRowSign()
    {
        await layouts.PublishAsync(new WarehouseLayout
        {
            Building = new Building(30_000, 20_000, 8_000),
            StorageClasses = [new StorageClass { Id = "farma", Name = "Farma", Color = "#0d9488", Mode = StorageClass.Exclusive }],
            Racks =
            [
                new Rack { Id = "a", Row = "A", X = 3_000, Z = 4_000, Depth = 1_000, Height = 3_500, Bays = [new Bay(1_800), new Bay(1_800)], Levels = [new RackLevel(150), new RackLevel(1_650)], StorageClass = "farma" },
                new Rack { Id = "b", Row = "B", X = 3_000, Z = 9_000, Depth = 1_000, Height = 3_500, Bays = [new Bay(1_800)], Levels = [new RackLevel(150)] },
            ],
        }, 5, "Șef Test", Now);

        var label = (await labels.ForAsync(codes: ["A-01-2"]))[0];
        Assert.Equal(("Farma", "#0d9488", true), (label.ClassName, label.ClassColor, label.Exclusive));

        var signs = await labels.RowsAsync();
        Assert.Equal(
            [new RowSign("A", 1, 2, 2, 3, "Farma", "#0d9488"), new RowSign("B", 1, 1, 1, 1, null, null)],
            signs);
    }
}
