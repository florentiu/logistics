using Logistics.Domain.LoadPlans;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Products;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Simulările de încărcare: regulile pozițiilor (aceleași mesaje ca <c>problem</c> din
/// Assets/app/packing.js, testat în tests/js/packing.test.js), sarcina utilă, marfa, și serviciul care
/// le salvează: spațiul vine din catalog, o salvare peste o versiune veche e refuzată.
/// </summary>
public sealed class LoadPlanTest
{
    private static readonly DateTimeOffset Now = RomanianClock.At(new DateTime(2026, 11, 27, 9, 0, 0));

    private static readonly LoadGoods Euro = new("eur", GoodsKind.Pallet, "Paleți EUR", 1_200, 800, 1_000, 500, Stackable: true, Quantity: 10);

    private static readonly LoadGoods Fragile = new("fragil", GoodsKind.Pallet, "Sticlă", 1_200, 800, 1_200, 300, Stackable: false, Quantity: 2);

    private readonly InMemoryLoadPlans plans = new();

    private readonly LoadPlanService service;

    private readonly InMemoryProducts products = new();

    public LoadPlanTest() => service = new LoadPlanService(plans, products, TestClock.At(Now.DateTime), new FixedUser(new Actor(9, "Ana Test")));

    private static LoadPlan Plan(params Placement[] placements) => new()
    {
        Name = "Import decembrie",
        Space = CargoSpaces.Find("40hc")!,
        Goods = [Euro, Fragile],
        Placements = placements,
    };

    [Fact]
    public void APlacementFollowsTheSameRulesAsInThePage()
    {
        // ca în packing.test.js: „a” (EUR, se stivuiește) la colț, „b” (sticla, nu) lângă el
        Placement[] below = [new("eur", 0, 0, 0), new("fragil", 0, 0, 800)];
        string[] Problems(Placement placement) => [.. LoadPlanRules.Problems(Plan([.. below, placement]))];

        Assert.Empty(Problems(new("eur", 3_000, 0, 0)));
        Assert.Empty(Problems(new("eur", 0, 1_000, 0)));
        Assert.Equal(["Paleți EUR: sub el e marfă care nu se stivuiește."], Problems(new("eur", 0, 1_200, 800)));
        Assert.Equal(["Sticlă: nu se stivuiește."], Problems(new("fragil", 0, 1_000, 0)));
        Assert.Equal(["Paleți EUR: nu stă pe destulă marfă."], Problems(new("eur", 700, 1_000, 0)));
        Assert.Equal(["Paleți EUR: se suprapune cu altă marfă.", "Paleți EUR: se suprapune cu altă marfă."], Problems(new("eur", 600, 0, 0)));
        Assert.Equal(["Paleți EUR: iese din spațiu."], Problems(new("eur", 11_000, 0, 0)));
    }

    [Fact]
    public void AGoodsTooTallForTheDoorStaysOut()
    {
        var tall = Euro with { Id = "inalt", Name = "Mașină", Height = 2_600, Quantity = 1 };
        var plan = Plan() with { Goods = [tall], Placements = [new("inalt", 0, 0, 0)] };

        Assert.Equal(["Mașină: nu trece prin ușă."], LoadPlanRules.Problems(plan));
        Assert.Empty(LoadPlanRules.Problems(plan with { Space = plan.Space with { Door = null } }));
    }

    [Fact]
    public void TwoIdenticalPiecesInTheSamePlaceOverlap()
    {
        var problems = LoadPlanRules.Problems(Plan(new("eur", 0, 0, 0), new("eur", 0, 0, 0)));

        Assert.Equal(["Paleți EUR: se suprapune cu altă marfă.", "Paleți EUR: se suprapune cu altă marfă."], problems);
    }

    [Fact]
    public void ThePlacedWeightStaysWithinThePayloadWhenItIsKnown()
    {
        var plan = Plan(new("eur", 0, 0, 0), new("eur", 1_200, 0, 0), new("eur", 2_400, 0, 0)) with { Space = CargoSpaces.Find("40hc")! with { Payload = 1_000 } };

        Assert.Equal(["Marfa pusă are 1.500 kg, peste sarcina utilă de 1.000 kg."], LoadPlanRules.Problems(plan));
        Assert.Empty(LoadPlanRules.Problems(plan with { Space = plan.Space with { Payload = null } }));
    }

    [Fact]
    public void ThePlacementsBelongToTheGoodsAndAreNoMoreThanItsQuantity()
    {
        var problems = LoadPlanRules.Problems(Plan(new("fragil", 0, 0, 0), new("fragil", 1_200, 0, 0), new("fragil", 2_400, 0, 0), new("lipsa", 4_000, 0, 0)));

        Assert.Equal(["O poziție e a unei mărfi care nu e în simulare (lipsa).", "Sticlă: 3 de poziții, dar doar 2 bucăți."], problems);
    }

    [Fact]
    public void TheGoodsHaveAWeightAQuantityAndTheirOwnKey()
    {
        var plan = Plan() with { Goods = [Euro with { Weight = 0 }, Euro with { Name = "Altul", Quantity = 0 }] };

        Assert.Equal(
            [
                "Paleți EUR: cheia mărfii lipsește sau se repetă.",
                "Paleți EUR: o bucată cântărește între 0,001 și 50.000 kg, cu cel mult 3 zecimale.",
                "Altul: cheia mărfii lipsește sau se repetă.",
                "Altul: cantitatea e între 1 și 5.000.",
            ],
            LoadPlanRules.Problems(plan));
    }

    [Fact]
    public async Task ANewPlanStartsFromTheStandardSpaceAndKeepsItsKindAndName()
    {
        var created = await service.CreateAsync("  Import decembrie ", "40hc", TestContext.Current.CancellationToken);
        Assert.Equal(("Import decembrie", CargoSpaces.Find("40hc"), 1, "Ana Test", Now), (created.Name, created.Space, created.Version, created.SavedBy, created.SavedAt));

        // măsurile și sarcina utilă sunt ale simulării; felul, caroseria, numele și (fără ușă în catalog) ușa, ale catalogului
        var edited = created with { Space = created.Space with { Length = 12_032, Payload = 28_000, Name = "Alt nume", Kind = CargoSpaceKind.Truck, Body = CargoBody.Curtain } };
        var saved = await service.SaveAsync(edited, TestContext.Current.CancellationToken);
        Assert.Equal((12_032, 28_000, "40' HC", CargoSpaceKind.Container, CargoBody.Dry, 2), (saved.Space.Length, saved.Space.Payload, saved.Space.Name, saved.Space.Kind, saved.Space.Body, saved.Version));

        var curtainsider = await service.CreateAsync("Pe drum", "curtainsider", TestContext.Current.CancellationToken);
        var withDoor = await service.SaveAsync(curtainsider with { Space = curtainsider.Space with { Door = new Door(2_000, 2_000) } }, TestContext.Current.CancellationToken);
        Assert.Null(withDoor.Space.Door);

        var unknown = await Assert.ThrowsAsync<InvalidLoadPlanException>(() => service.CreateAsync("X", "53hc", TestContext.Current.CancellationToken));
        Assert.Equal("Alege containerul sau camionul.", unknown.Message);
    }

    [Fact]
    public async Task AnInvalidPlanIsNotSavedAndAnOldVersionIsRefused()
    {
        var created = await service.CreateAsync("Import", "20dv", TestContext.Current.CancellationToken);
        var withGoods = await service.SaveAsync(created with { Goods = [Euro], Placements = [new("eur", 0, 0, 0)] }, TestContext.Current.CancellationToken);

        var invalid = await Assert.ThrowsAsync<InvalidLoadPlanException>(() =>
            service.SaveAsync(withGoods with { Placements = [new("eur", 0, 0, 0), new("eur", 0, 0, 0)] }, TestContext.Current.CancellationToken));
        Assert.Equal(["Paleți EUR: se suprapune cu altă marfă.", "Paleți EUR: se suprapune cu altă marfă."], invalid.Problems);
        Assert.Equal(withGoods, await service.GetAsync(created.Id!.Value, TestContext.Current.CancellationToken));

        await Assert.ThrowsAsync<ConcurrentChangeException>(() => service.SaveAsync(created with { Name = "Peste cea veche" }, TestContext.Current.CancellationToken));

        await service.DeleteAsync(created.Id.Value, TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<LoadPlanNotFoundException>(() => service.SaveAsync(withGoods, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<LoadPlanNotFoundException>(() => service.GetAsync(created.Id.Value, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OnlyProductsWithTheWholePalletInTheirSheetGoIntoAPlan()
    {
        await products.SaveAsync(
        [
            new ProductSheet("SKU-1", "Tricouri bumbac", "BUC", 1_200, 800, 1_400, 520m, 240, Stackable: true),
            new ProductSheet("SKU-2", "Prosoape", "BUC", 1_200, 800, 1_100, null, 60), // fără greutate
            new ProductSheet("SKU-3", "Tricouri polo", "BUC", PerPallet: 100), // doar bucățile pe palet
            new ProductSheet("SKU-4", "Șosete", "PER", 1_200, 1_000, 1_000, 300m, 500),
        ]);

        Assert.Equal(["SKU-1", "SKU-4"], (await service.ProductsAsync("", TestContext.Current.CancellationToken)).Select(sheet => sheet.Code));
        Assert.Equal(["SKU-1"], (await service.ProductsAsync("tricouri", TestContext.Current.CancellationToken)).Select(sheet => sheet.Code));
        Assert.Equal(["SKU-4"], (await service.ProductsAsync(" sku-4 ", TestContext.Current.CancellationToken)).Select(sheet => sheet.Code));

        // în simulare, produsul e un palet, cu codul lui
        var plan = Plan() with { Goods = [Euro with { Id = "p1", Product = "SKU-1" }, Euro with { Id = "p2", Kind = GoodsKind.Box, Product = "SKU-4" }] };
        Assert.Equal(["Paleți EUR: un produs din fișe e un palet, cu codul lui."], LoadPlanRules.Problems(plan));
    }
}
