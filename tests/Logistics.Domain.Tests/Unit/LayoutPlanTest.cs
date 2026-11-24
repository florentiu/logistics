using System.Text.Json;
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
/// Depozitul după configurația publicată, pe depozitul demo (tests/Support/fixtures/warehouse-layout.json:
/// rândurile A–L, A și B Electronice, C și D Farma exclusiv, E și F Industrial, G și H Retail,
/// I–L fără clasă, rampa 1 pe peretele de est): unde se pune marfa, ce rafturi o refuză și
/// drumul de culegere.
/// </summary>
public sealed class LayoutPlanTest : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = RomanianClock.At(new DateTime(2026, 11, 24, 9, 0, 0));

    private readonly InMemoryWarehouse warehouse = new();
    private readonly InMemoryLayouts layouts = new();
    private readonly WarehouseService service;
    private WarehouseLayout demo = null!;

    public LayoutPlanTest()
    {
        var clock = TestClock.At(Now.DateTime);
        var user = new FixedUser(new Actor(9, "Ana Test"));
        service = new WarehouseService(warehouse, layouts, new InMemoryProducts(), new InMemoryPicks(), new RotationPolicy(new InMemoryProducts(), new SettingsStore(new InMemorySettings()), layouts), new InMemoryUnitOfWork(), new HistoryLog(new InMemoryHistory(), clock, user), clock, user);
    }

    public async ValueTask InitializeAsync()
    {
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(Repository.Root, "tests", "Support", "fixtures", "warehouse-layout.json")));
        demo = DocumentJson.Read<WarehouseLayout>(fixture.RootElement.GetProperty("layout"));
        await warehouse.AddLocationsAsync([.. LayoutLocations.Of(demo), Location.Receiving()]);
        await layouts.PublishAsync(demo, LayoutLocations.Count(demo), "Șef Test", Now);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public void TheClassOfAProductAndOfARackComeFromTheLayout()
    {
        var plan = LayoutPlan.Of(demo);

        Assert.Equal("farma", plan.ClassOf("PH-104")?.Id);
        Assert.Null(plan.ClassOf("X-1"));
        Assert.Equal(("electronice", "farma", null), (plan.ClassAt("A-01-1")?.Id, plan.ClassAt("D-06-4")?.Id, plan.ClassAt("K-01-1")?.Id));
        Assert.True(plan.Accepts("A-01-1", "X-1"));     // Electronice doar o preferă
        Assert.False(plan.Accepts("C-01-1", "EL-200")); // Farma o primește doar pe ea
        Assert.True(plan.Accepts("C-01-1", "ph-9"));
        Assert.True(LayoutPlan.Empty.Accepts("C-01-1", "EL-200"));
    }

    [Fact]
    public async Task GoodsGoToTheRowsOfTheirClassNearestTheDock()
    {
        await ReceiveAsync("PH-104", "EL-200", "X-1");

        Assert.Equal("D-01-1", (await service.SuggestAsync("PH-104"))?.Code); // Farma, cel mai aproape de rampă
        Assert.Equal("B-01-1", (await service.SuggestAsync("EL-200"))?.Code); // Electronice
        Assert.Equal("I-01-1", (await service.SuggestAsync("X-1"))?.Code);    // fără clasă: întâi rândurile fără clasă

        await service.PutawayAsync("PH-104", 2, "D-02-1");
        Assert.Equal("D-02-1", (await service.SuggestAsync("PH-104"))?.Code); // unde e deja

        var all = await service.SuggestAllAsync(["PH-104", "X-1"]);
        Assert.Equal(("D-02-1", "I-01-1"), (all["PH-104"]?.Code, all["X-1"]?.Code));
    }

    [Fact]
    public async Task AnExclusiveRowRefusesOtherGoodsAndAPreferredOneTakesThem()
    {
        await ReceiveAsync("EL-200", "X-1");

        var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.PutawayAsync("EL-200", 1, "C-01-1"));
        Assert.Equal("Raftul C-01-1 e doar pentru marfa din clasa Farma.", refused.Message);
        Assert.Equal("A-01-1", (await service.PutawayAsync("X-1", 1, "A-01-1")).To);
    }

    [Fact]
    public async Task WhenTheRowsOfAClassAreFullItsGoodsGoToRowsWithoutClass()
    {
        await ReceiveAsync("PH-104");
        foreach (var location in LayoutLocations.Of(demo).Where(l => l.Row is "C" or "D"))
        {
            await warehouse.SaveLocationAsync(location.Block("Inventar"));
        }

        Assert.Equal("I-01-1", (await service.SuggestAsync("PH-104"))?.Code);
    }

    [Fact]
    public void PickingGoesAisleByAisleInAnS()
    {
        var plan = LayoutPlan.Of(demo);

        // culoarul 1 (A, B) de la vest la est, culoarul 2 (C, D) înapoi, de la est la vest; în același loc, de jos în sus
        Assert.Equal(
            ["B-06-1", "A-06-2", "A-01-1", "C-01-1", "D-01-1", "C-06-1"],
            plan.InRoute(["C-06-1", "A-01-1", "D-01-1", "A-06-2", "B-06-1", "C-01-1"]));
        Assert.Equal(["A-01-1", "B-01-1"], LayoutPlan.Empty.InRoute(["B-01-1", "A-01-1"])); // fără plan: după cod
        Assert.Equal(int.MaxValue, plan.RouteIndex("Z-01-1"));
    }

    private async Task ReceiveAsync(params string[] products)
    {
        foreach (var product in products)
        {
            await warehouse.RecordAsync(new StockMove(Now, MoveKind.Receipt, product, $"Produs {product}", "BUC", 10, null, Location.ReceivingCode, "AVZ-1", "Ana Test"));
        }
    }
}
