using Logistics.Domain.History;
using Logistics.Domain.Inbound;
using Logistics.Domain.Settings;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Domain.Warehouse.Products;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using RackType = Logistics.Domain.Warehouse.Layout.Rack;

namespace Logistics.Tests.Unit;

/// <summary>
/// Capacitatea locațiilor: spațiul din configurație (paleții pe lățimea coloanei sau pe adâncimea
/// locului de la sol, volumul, sarcina pe locație), ocuparea din fișele produselor, cât mai încape,
/// depozitarea și mutarea care refuză ce nu încape, sugestia care caută loc pentru toată cantitatea,
/// fișele (salvate de mână sau importate din CSV).
/// </summary>
public sealed class CapacityTest : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = RomanianClock.At(new DateTime(2026, 11, 24, 9, 0, 0));

    // din paletul plin, împărțit la bucățile de pe el: SKU-1, 40 pe paletul de 1.200 × 800 × 375 mm și
    // 400 kg, deci o bucată are 0,009 m³ și 10 kg; SKU-2, 50 pe paletul de 1,2 m³ (0,024 m³ bucata),
    // fără greutate; SKU-3: fără fișă
    private static readonly ProductSheet Sku1 = new("SKU-1", "Tricouri", "BUC", 1_200, 800, 375, 400m, 40);
    private static readonly ProductSheet Sku2 = new("SKU-2", "Prosoape", "BUC", 1_200, 1_000, 1_000, null, 50);

    private readonly InMemoryWarehouse warehouse = new();
    private readonly InMemoryLayouts layouts = new();
    private readonly InMemoryProducts products = new();
    private readonly InMemoryHistory history = new();
    private readonly WarehouseService service;
    private readonly ProductService sheets;
    private readonly WarehouseLayout layout;

    public CapacityTest()
    {
        var clock = TestClock.At(Now.DateTime);
        var user = new FixedUser(new Actor(9, "Ana Test"));
        var log = new HistoryLog(history, clock, user);
        service = new WarehouseService(warehouse, layouts, products, new InMemoryPicks(), new RotationPolicy(products, new SettingsStore(new InMemorySettings()), layouts), new InMemoryUnitOfWork(), log, clock, user);
        sheets = new ProductService(products, warehouse, new InMemoryUnitOfWork(), log, clock, user);

        // A: paletizare, coloanele de 1,8 și 2,7 m, 1.000 kg pe locație (600 la nivelul 2);
        // B: polițe de 1 × 0,6 m, la 0,4 m; C: stivuire la sol, locuri de 1,3 × 2,4 m
        layout = new WarehouseLayout
        {
            Building = new Building(30_000, 20_000, 8_000),
            Racks =
            [
                new RackType
                {
                    Id = "rack-A", Row = "A", X = 3_000, Z = 4_000, Depth = 1_000, Height = 3_300, MaxLoad = 1_000,
                    Bays = [new Bay(1_800), new Bay(2_700)],
                    Levels = [new RackLevel(150), new RackLevel(1_650, MaxLoad: 600)],
                },
                new RackType
                {
                    Id = "rack-B", Row = "B", Type = RackType.Shelf, X = 3_000, Z = 8_000, Depth = 600, Height = 900,
                    Bays = [new Bay(1_000)],
                    Levels = [new RackLevel(100), new RackLevel(500)],
                },
                new RackType
                {
                    Id = "rack-C", Row = "C", Type = RackType.Floor, X = 3_000, Z = 12_000, Depth = 2_400, Height = 2_600,
                    Bays = [new Bay(1_300)],
                    Levels = [new RackLevel(0), new RackLevel(1_300)],
                },
            ],
        };
    }

    public async ValueTask InitializeAsync()
    {
        await warehouse.AddLocationsAsync([.. LayoutLocations.Of(layout), Location.Receiving()]);
        await layouts.PublishAsync(layout, LayoutLocations.Count(layout), "Șef Test", Now);
        await products.SaveAsync([Sku1, Sku2]);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public void TheSpaceOfALocationComesFromItsRack()
    {
        var plan = LayoutPlan.Of(layout);
        var a11 = plan.SpaceAt("A-01-1")!;
        var a21 = plan.SpaceAt("A-02-1")!;

        Assert.Equal((1_800, 1_000, 1_500, 1_000, 2), (a11.Width, a11.Depth, a11.Clearance, a11.MaxLoad, a11.Pallets));
        Assert.Equal(3, a21.Pallets); // 2,7 m: trei paleți
        Assert.Equal(2.295, a11.Volume, 6);
        Assert.Equal((1_500, 600), (plan.SpaceAt("A-01-2")!.Clearance, plan.SpaceAt("A-01-2")!.MaxLoad)); // ultimul nivel: cât cel de dedesubt; sarcina nivelului
        Assert.Equal((null, 400, null), (plan.SpaceAt("B-01-1")!.Pallets, plan.SpaceAt("B-01-2")!.Clearance, plan.SpaceAt("B-01-1")!.MaxLoad)); // polițele n-au paleți
        Assert.Equal(2, plan.SpaceAt("C-01-1")!.Pallets); // 2,4 m adâncime: doi paleți, unul în spatele altuia
        Assert.Null(plan.SpaceAt("Z-01-1"));
    }

    [Fact]
    public void TheFillCountsStartedPalletsVolumeAndWeightAndRoomIsTheTightestMeasure()
    {
        var space = LayoutPlan.Of(layout).SpaceAt("A-01-1")!;
        var known = new Dictionary<string, ProductSheet> { ["SKU-1"] = Sku1, ["SKU-2"] = Sku2 };

        var fill = Capacity.Fill(space, [("SKU-1", 30), ("SKU-2", 10), ("SKU-3", 5)], known);
        Assert.Equal((2, 300m, 1), (fill.Pallets, fill.Weight, fill.Unknown)); // un palet început din fiecare
        Assert.Equal(0.51, fill.Volume!.Value, 6); // 30 × 0,009 + 10 × 0,024 m³
        Assert.Equal((1.0, 0.3), (fill.PalletRatio, fill.WeightRatio));
        Assert.True(fill.IsFull);
        Assert.False(fill.IsOver);
        Assert.Equal("2 paleți din 2", fill.Worst());

        // paleții: 2 × 40 − 50 = 30; greutatea: 500 kg liberi = 50; volumul: mult
        Assert.Equal(30m, Capacity.Room(space, [("SKU-1", 50)], known, "SKU-1"));
        Assert.Null(Capacity.Room(space, [("SKU-1", 50)], known, "SKU-3")); // fără fișă: nu se știe
        Assert.Equal(60m, Capacity.Room(LayoutPlan.Of(layout).SpaceAt("A-01-2")!, [], known, "SKU-1")); // 600 kg / 10 kg
        Assert.Null(Capacity.Fill(space, [("SKU-3", 5)], known).Ratio);
    }

    [Fact]
    public async Task PutawayAndRelocationRefuseWhatDoesNotFitAndSayHowMuchStillFits()
    {
        await service.ReceiveAsync(Received(("SKU-1", 200), ("SKU-3", 1_000)));

        await service.PutawayAsync("SKU-1", 60, "A-01-1"); // 2 paleți, 600 kg
        var refused = await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.PutawayAsync("SKU-1", 30, "A-01-1"));
        Assert.Equal("Nu încape pe A-01-1: ar fi 3 paleți din 2. Mai încap 20 BUC.", refused.Message);
        var heavy = await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.PutawayAsync("SKU-1", 70, "A-01-2"));
        Assert.Equal("Nu încape pe A-01-2: ar fi 700 din 600 kg. Mai încap 60 BUC.", heavy.Message);
        await service.PutawayAsync("SKU-3", 1_000, "A-01-1"); // fără fișă: încape oriunde

        await service.PutawayAsync("SKU-1", 40, "A-02-1");
        var moved = await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.RelocateAsync("SKU-1", 40, "A-02-1", "A-01-1"));
        Assert.Equal("Nu încape pe A-01-1: ar fi 3 paleți din 2. Mai încap 20 BUC.", moved.Message);
        await service.RelocateAsync("SKU-1", 20, "A-02-1", "A-01-1");
        var full = await Assert.ThrowsAsync<InvalidStockMoveException>(() => service.RelocateAsync("SKU-1", 1, "A-02-1", "A-01-1"));
        Assert.Equal("Nu încape pe A-01-1: ar fi 3 paleți din 2. Locația e plină.", full.Message);
    }

    [Fact]
    public async Task TheSuggestionLooksForRoomForTheWholeQuantityThenForTheMostRoom()
    {
        await service.ReceiveAsync(Received(("SKU-1", 600), ("SKU-3", 5)));
        await service.PutawayAsync("SKU-1", 60, "A-01-1"); // mai încap 20

        Assert.Equal(new Placement((await warehouse.LocationAsync("A-01-1"))!, 20), await service.PlaceAsync("SKU-1", 20)); // unde e deja, dacă încape
        var next = await service.PlaceAsync("SKU-1", 40);
        Assert.Equal(("A-02-1", 100m), (next!.Location.Code, next.Room)); // 3 paleți = 120, dar 1.000 kg / 10 kg = 100
        var most = await service.PlaceAsync("SKU-1", 500);
        Assert.Equal(("A-02-1", 100m), (most!.Location.Code, most.Room)); // nicăieri nu încap 500: unde încap cele mai multe
        Assert.Equal(("A-02-1", (decimal?)null), ((await service.PlaceAsync("SKU-3", 5_000))!.Location.Code, (await service.PlaceAsync("SKU-3", 5_000))!.Room)); // fără fișă, ca înainte
        Assert.Equal("A-01-1", (await service.SuggestAllAsync(["SKU-1"]))["SKU-1"]?.Code); // fără cantitate: unde e deja, cât mai încape ceva

        // marfa pe paleți rămâne pe rafturile de paleți, chiar dacă pe polițe ar încăpea, după volum, toată
        await products.SaveAsync([new ProductSheet("SKU-5", "Nasturi", "BUC", 1_200, 800, 1_000, null, 1_000)]);
        var pallets = await service.PlaceAsync("SKU-5", 5_000);
        Assert.Equal(("A-02-1", 3_000m), (pallets!.Location.Code, pallets.Room));
        await products.SaveAsync([new ProductSheet("SKU-5", "Nasturi", "BUC", 1_200, 800, 1_000)]); // fără bucățile de pe palet: unde încape tot
        Assert.Equal("A-02-1", (await service.PlaceAsync("SKU-5", 5_000))!.Location.Code);
    }

    [Fact]
    public async Task AProductSheetTakesItsNameFromStockAndIsRefusedWithWrongMeasures()
    {
        await service.ReceiveAsync(Received(("SKU-9", 10)));

        var saved = await sheets.SaveAsync(new ProductSheet(" SKU-9 ", "", "", 1_200, 800, 1_100, 260m, 24, Stackable: false));
        Assert.Equal(("SKU-9", "Tricouri", "BUC", "Ana Test"), (saved.Code, saved.Name, saved.Unit, saved.UpdatedBy));
        Assert.Equal("Palet 1.200 × 800 × 375 mm · 2,5 kg · 40 pe palet · se stivuiește", ProductService.Summary(Sku1 with { PalletWeight = 2.5m, Stackable = true }));
        Assert.Equal("Tricouri: Palet 1.200 × 800 × 1.100 mm · 260 kg · 24 pe palet · nu se stivuiește", history.All.Single(e => e.Action == HistoryAction.ProductUpdated).Description());

        var wrong = await Assert.ThrowsAsync<InvalidProductException>(() => sheets.SaveAsync(new ProductSheet("SKU-9", "Tricouri", "BUC", 0, 400, 300, -1m, 0)));
        Assert.Equal(
            ["Laturile paletului sunt între 1 și 20.000 mm.", "Paletul plin cântărește între 0,001 și 50.000 kg, cu cel mult 3 zecimale.", "Pe un palet intră între 1 și 1.000.000 de bucăți."],
            wrong.Errors);
        await Assert.ThrowsAsync<InvalidProductException>(() => sheets.SaveAsync(new ProductSheet("NU-E", "", "", 1, 1, 1)));
    }

    [Fact]
    public async Task AnImportAddsAndCompletesSheetsAndAnEmptyCellKeepsWhatWasThere()
    {
        await service.ReceiveAsync(Received(("SKU-9", 10)));

        var first = await sheets.ImportAsync("cod;denumire;um;lungime_palet_mm;latime_palet_mm;inaltime_palet_mm;greutate_palet_kg;buc_pe_palet;stivuibil\r\nSKU-9;;;1.200;800;1.100;260,5;40;da\r\nNOU-1;\"Șosete; bumbac\";per;;;;0,25;;\r\n");
        Assert.Equal(new ProductImport(2, 0), first);
        Assert.Equal(new ProductSheet("SKU-9", "Tricouri", "BUC", 1_200, 800, 1_100, 260.5m, 40, Now, "Ana Test", Stackable: true), await products.FindAsync("SKU-9"));
        Assert.Equal(("Șosete; bumbac", "PER", 0.25m), ((await products.FindAsync("NOU-1"))!.Name, (await products.FindAsync("NOU-1"))!.Unit, (await products.FindAsync("NOU-1"))!.PalletWeight));

        Assert.Equal(new ProductImport(0, 1), await sheets.ImportAsync("Cod,Buc pe palet\nSKU-9,48\n"));
        Assert.Equal((260.5m, 48, 1_200, (bool?)true), ((await products.FindAsync("SKU-9"))!.PalletWeight, (await products.FindAsync("SKU-9"))!.PerPallet, (await products.FindAsync("SKU-9"))!.PalletLength, (await products.FindAsync("SKU-9"))!.Stackable));

        var wrong = await Assert.ThrowsAsync<InvalidProductException>(() => sheets.ImportAsync("cod;greutate_palet_kg;stivuibil\nX;abc;da\n;1;\nX;2;poate"));
        Assert.Equal(
            ["Rândul 2: „abc” la greutate_palet_kg nu e un număr (zecimalele cu virgulă).", "Rândul 3: lipsește codul.", "Rândul 4: „poate” la stivuibil nu e da sau nu; codul X apare de două ori."],
            wrong.Errors);
        Assert.Equal("Antetul nu are coloana „cod” (cod;denumire;um;lungime_palet_mm;latime_palet_mm;inaltime_palet_mm;greutate_palet_kg;buc_pe_palet;stivuibil;rotatie).", (await Assert.ThrowsAsync<InvalidProductException>(() => sheets.ImportAsync("produs;greutate\nX;1"))).Errors[0]);

        // un fișier de dinainte, cu măsurile unei bucăți, nu se citește ca paletul
        var old = await Assert.ThrowsAsync<InvalidProductException>(() => sheets.ImportAsync("cod;lungime_mm;greutate_kg\nSKU-9;300;10"));
        Assert.Equal("Coloana „lungime_mm” era a unei bucăți: fișa are acum paletul plin (lungime_palet_mm, latime_palet_mm, inaltime_palet_mm, greutate_palet_kg). Schimbă antetul și măsurile.", old.Errors[0]);
        Assert.Equal(2, history.All.Count(e => e.Action == HistoryAction.ProductsImported));
        Assert.Equal("2 fișe · 2 produse noi", history.All.First(e => e.Action == HistoryAction.ProductsImported).Description());
    }

    [Fact]
    public void TheCsvIsWrittenForExcelAndReadBack()
    {
        var csv = ProductCsv.Write([Sku1 with { PalletWeight = 400.5m, Stackable = false }, new ProductSheet("X;1", "A \"bun\"", "KG")]);

        Assert.Equal("cod;denumire;um;lungime_palet_mm;latime_palet_mm;inaltime_palet_mm;greutate_palet_kg;buc_pe_palet;stivuibil;rotatie\r\nSKU-1;Tricouri;BUC;1200;800;375;400,5;40;nu;\r\n\"X;1\";\"A \"\"bun\"\"\";KG;;;;;;;\r\n", csv);
        var (rows, errors) = ProductCsv.Read(csv);
        Assert.Empty(errors);
        Assert.Equal([new ProductRow(2, "SKU-1", "Tricouri", "BUC", 1_200, 800, 375, 400.5m, 40, Stackable: false), new ProductRow(3, "X;1", "A \"bun\"", "KG", null, null, null, null, null)], rows);
    }

    /// <summary>O sosire recepționată, cu produsele date (cod, primit).</summary>
    private static Arrival Received(params (string Code, decimal Received)[] counts)
    {
        var at = RomanianClock.At(new DateTime(2026, 11, 18, 10, 0, 0));

        return Arrival.Announce("AVZ-1", "Textil Prod SRL", null, at, 60, 1, null, counts.Select(c => new ArrivalLine(c.Code, "Tricouri", "BUC", 1_000)), at.AddDays(-1))
            .CheckIn("B 1 ABC", at)
            .DockAt(1, at.AddMinutes(5))
            .Receive(counts.ToDictionary(c => c.Code, c => new LineCount(c.Received, 0)), at.AddMinutes(50));
    }
}
