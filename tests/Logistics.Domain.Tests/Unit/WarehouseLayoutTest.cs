using System.Text.Json;
using Logistics.Domain.History;
using Logistics.Domain.Settings;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using RackType = Logistics.Domain.Warehouse.Layout.Rack;

namespace Logistics.Tests.Unit;

/// <summary>
/// Configurația depozitului, în memorie: locațiile care ies din ea, regulile (structura la orice
/// salvare, așezarea la publicare), configurația de pornire din locațiile de acum, ciorna cu
/// revizie și publicarea, care face și scoate locațiile doar cât nu pierde marfă.
/// </summary>
public sealed class WarehouseLayoutTest
{
    private static readonly DateTimeOffset Now = RomanianClock.At(new DateTime(2026, 11, 24, 9, 0, 0));

    private readonly InMemoryWarehouse warehouse = new();
    private readonly InMemoryLayouts store = new();
    private readonly InMemoryHistory history = new();
    private readonly LayoutValidator validator = new();
    private readonly LayoutService service;
    private readonly WarehouseService stock;

    public WarehouseLayoutTest()
    {
        var clock = TestClock.At(Now.DateTime);
        var user = new FixedUser(new Actor(9, "Dan Test"));
        var log = new HistoryLog(history, clock, user);
        service = new LayoutService(store, warehouse, validator, new InMemoryUnitOfWork(), log, clock, user);
        stock = new WarehouseService(warehouse, store, new InMemoryProducts(), new InMemoryPicks(), new RotationPolicy(new InMemoryProducts(), new SettingsStore(new InMemorySettings()), store), new InMemoryUnitOfWork(), log, clock, user);
    }

    // ---------- locațiile ----------

    [Fact]
    public void EveryColumnAndLevelIsALocationExceptTheSkippedCells()
    {
        var layout = Hall(Rack("A", 3, 2) with { Skip = [new Cell(2, 2)] });

        Assert.Equal(["A-01-1", "A-01-2", "A-02-1", "A-03-1", "A-03-2"], LayoutLocations.Of(layout).Select(l => l.Code));
        Assert.Equal(5, LayoutLocations.Count(layout));
        Assert.All(LayoutLocations.Of(layout), location => Assert.Equal(("A", false), (location.Row, location.IsBlocked)));
    }

    [Fact]
    public void TheDocumentKeepsItsJsonShapeAndTheDrawingOptionsOfEquipment()
    {
        const string json = """
            {"version":1,"building":{"length":30000,"width":20000,"height":8000},
             "racks":[{"id":"r","row":"A","x":3000,"z":4000,"rotation":0,"depth":1000,"height":3500,
                       "bays":[{"width":1800}],"levels":[{"elevation":150}],"storageClass":"frig"}],
             "storageClasses":[{"id":"frig","name":"Frig","color":"#0ea5e9","mode":"exclusive","prefixes":["FR-"]}],
             "equipment":[{"id":"belt","kind":"conveyor","x":20000,"z":5000,"length":11750,"rfid":{"at":5850}}]}
            """;
        var layout = DocumentJson.Read<WarehouseLayout>(json);

        Assert.Equal(("pallet", "forward", 1), (layout.Racks[0].Type, layout.Racks[0].Numbering, layout.Racks[0].Bays.Count));
        Assert.True(layout.Class("frig")!.IsExclusive);
        var again = JsonDocument.Parse(layout.ToJson()).RootElement;
        Assert.Equal(11750, again.GetProperty("equipment")[0].GetProperty("length").GetInt32());
        Assert.Equal(5850, again.GetProperty("equipment")[0].GetProperty("rfid").GetProperty("at").GetInt32());
        Assert.False(again.TryGetProperty("minAisle", out _)); // ce lipsește nu se scrie
    }

    /// <summary>
    /// Depozitul de probă al desenului (<c>Assets/warehouse/demo.js</c>), cu locațiile pe care
    /// le dă desenul (tests/Support/fixtures/warehouse-layout.json, scos din JS): serverul îl citește,
    /// îl găsește bun de publicat și face exact aceleași locații, în aceeași ordine.
    /// </summary>
    [Fact]
    public async Task TheDrawingAndTheServerAgreeOnTheDemoWarehouse()
    {
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(Repository.Root, "tests", "Support", "fixtures", "warehouse-layout.json")));
        var layout = DocumentJson.Read<WarehouseLayout>(fixture.RootElement.GetProperty("layout"));

        var result = await validator.ForPublishAsync(layout);
        Assert.True(result.IsValid, string.Join("\n", result.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}")));
        Assert.Equal(
            fixture.RootElement.GetProperty("locations").EnumerateArray().Select(code => code.GetString()),
            LayoutLocations.Of(layout).Select(location => location.Code));
        Assert.Equal(288, LayoutLocations.Count(layout));
        Assert.True(layout.Class("farma")!.Matches("PH-104"));
    }

    [Fact]
    public void AStorageClassTakesProductsByCodeOrByTheBeginningOfTheCode()
    {
        var cold = new StorageClass { Id = "frig", Name = "Frig", Color = "#0ea5e9", Prefixes = ["FR-"], Products = ["LAPTE-1"] };

        Assert.True(cold.Matches("fr-0042"));
        Assert.True(cold.Matches("LAPTE-1"));
        Assert.False(cold.Matches("LAPTE-12"));
        Assert.False(cold.Matches("X-FR-1"));
    }

    // ---------- regulile ----------

    [Fact]
    public async Task AWellPlacedWarehouseIsValidAndRacksMayStandBackToBack()
    {
        var result = await validator.ForPublishAsync(Pair());

        Assert.True(result.IsValid, string.Join("\n", result.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}")));
    }

    [Fact]
    public async Task TheStructureNeedsValidCodesUniqueRowsRisingLevelsAndKnownClasses()
    {
        var layout = Hall(
            Rack("a1"),
            Rack("B"),
            Rack("B") with { Id = "rack-B2", Levels = [new RackLevel(1500), new RackLevel(1000)] },
            Rack("C") with { StorageClass = "nu-exista" });

        var errors = Errors(await validator.ValidateAsync(layout));

        Assert.Contains(("Racks[0].Row", "Codul rândului are 1–4 litere mari sau cifre (A, B2, R01)."), errors);
        Assert.Contains(("Racks[2]", "Rândul B apare de două ori."), errors);
        Assert.Contains(("Racks[2].Levels", "Nivelurile urcă de jos în sus și rămân sub capătul stâlpilor."), errors);
        Assert.Contains(("Racks[3].StorageClass", "Rândul C are o clasă de marfă care nu mai există."), errors);
    }

    [Fact]
    public async Task EachKindOfRackHasItsOwnLimitsAndTheSameLocationCodes()
    {
        var good = Hall(
            Rack("A") with { Type = RackType.Shelf, Depth = 600, Height = 1_300, Bays = [.. Enumerable.Repeat(new Bay(1_000), 3)], Levels = [new(100), new(500), new(900)] },
            Rack("B") with { Type = RackType.Floor, Z = 7_500, Depth = 1_200, Height = 2_600, Bays = [.. Enumerable.Repeat(new Bay(1_300), 3)], Levels = [new(0), new(1_300)] },
            Rack("C") with { Type = RackType.Cantilever, Z = 11_500, Depth = 1_000, Height = 2_000, Bays = [.. Enumerable.Repeat(new Bay(1_500), 3)], Levels = [new(300), new(1_100)] });

        var result = await validator.ForPublishAsync(good);
        Assert.True(result.IsValid, string.Join("\n", result.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}")));
        Assert.Equal(["A-01-1", "A-01-2", "A-01-3"], LayoutLocations.Of(good).Take(3).Select(l => l.Code));
        Assert.Equal(21, LayoutLocations.Count(good));
        var plan = LayoutPlan.Of(good);
        Assert.Equal((RackType.Shelf, RackType.Floor, RackType.Cantilever, RackType.Pallet), (plan.TypeAt("A-01-1"), plan.TypeAt("B-03-2"), plan.TypeAt("C-02-1"), plan.TypeAt("Z-01-1")));
        Assert.Equal(("Polițe", "Stivuire la sol"), (good.Racks[0].TypeTitle, good.Racks[1].TypeTitle));
        Assert.Contains("\"type\":\"floor\"", JsonSerializer.Serialize(good, DocumentJson.Options), StringComparison.Ordinal);

        var bad = Hall(
            Rack("A") with { Type = "drive-in" },
            Rack("B") with { Type = RackType.Shelf, Depth = 2_000, Bays = [new Bay(3_500), new Bay(1_000)] },
            Rack("C") with { Type = RackType.Floor, Height = 3_000, Levels = [.. Enumerable.Range(0, 9).Select(l => new RackLevel(150 + (l * 300)))] },
            Rack("D") with { Type = RackType.Cantilever, Depth = 3_000, Bays = [new Bay(4_000)] });

        Assert.Equal(
            [
                ("Racks[0].Type", "Felul raftului nu e cunoscut."),
                ("Racks[1].Depth", "Polițele au cel mult 1,5 m adâncime."),
                ("Racks[1].Bays[0]", "O coloană de polițe are cel mult 3 m."),
                ("Racks[2].Levels", "La stivuirea la sol, primul nivel e pe podea (0 m)."),
                ("Racks[2].Levels", "La stivuirea la sol, cel mult 8 paleți unul peste altul."),
                ("Racks[3].Depth", "Brațele consolei au cel mult 2,5 m."),
                ("Racks[3].Bays[0]", "Stâlpii consolei sunt la cel mult 3 m unul de altul."),
            ],
            Errors(await validator.ValidateAsync(bad)));
    }

    [Fact]
    public async Task AnIncompleteDocumentIsRefusedWithoutBreakingTheRules()
    {
        var layout = DocumentJson.Read<WarehouseLayout>("""{"building":{"length":30000,"width":20000,"height":8000},"racks":[null]}""");

        Assert.Equal([("Layout", "Configurația nu e întreagă: lipsesc părți din document.")], Errors(await validator.ForPublishAsync(layout)));
    }

    [Fact]
    public async Task RacksStayInTheHallOffColumnsAndBlockingZonesAndApartFromEachOther()
    {
        var layout = Hall(
            Rack("A") with { X = 28_000 },                       // iese din hală pe est
            Rack("B") with { Z = 8_000 },
            Rack("C") with { Z = 8_500 },                        // peste B
            Rack("D") with { Z = 17_000, Rotation = 180 },       // spre sud: culoarul ar ieși din hală
            Rack("E") with { X = 15_000, Z = 6_000 }) with
        {
            Zones = [new Zone { Id = "rec", Kind = "receiving", Name = "RECEPȚIE", X = 14_000, Z = 5_500, Length = 6_000, Width = 3_000 }],
        };

        var errors = Errors(await validator.ForPublishAsync(layout));

        Assert.Contains(("Racks[0]", "Rândul A iese din hală."), errors);
        Assert.Contains(("Racks[1]", "Rândul B se suprapune cu rândul C."), errors);
        Assert.Contains(("Racks[4]", "Rândul E e peste zona „RECEPȚIE”."), errors);
        Assert.Contains(("Racks[3]", "În fața rândului D nu încape culoarul de 2,5 m: e prea aproape de perete."), errors);
        Assert.DoesNotContain(errors, e => e.Field == "Racks[2]" && e.Message.Contains("se suprapune", StringComparison.Ordinal)); // o singură dată, la primul
    }

    [Fact]
    public async Task ARackOverAColumnOrWithoutItsAisleIsRefused()
    {
        // stâlpii: pe pereții de nord și de sud, de 32 cm, la 20 cm de perete
        var overColumn = Hall(Rack("A") with { X = 0, Z = 0, Rotation = 180 });
        Assert.Contains(("Racks[0]", "Rândul A e peste un stâlp al halei."), Errors(await validator.ForPublishAsync(overColumn)));

        // culoar de 3 m cerut: rândurile față în față la 2,6 m
        var narrow = Hall(Rack("A") with { Rotation = 180 }, Rack("B") with { Z = 4_000 + 1_000 + 2_600 }) with { MinAisle = 3_000 };
        var errors = Errors(await validator.ForPublishAsync(narrow));
        Assert.Contains(("Racks[0]", "În fața rândului A nu încape culoarul de 3 m: e prea aproape de rândul B."), errors);
        Assert.Contains(("Racks[1]", "În fața rândului B nu încape culoarul de 3 m: e prea aproape de rândul A."), errors);
    }

    [Theory]
    [InlineData(0, 3000, 3000, 5400, 1000)]     // fața spre nord: culoarul deasupra
    [InlineData(180, 3000, 5000, 5400, 1000)]   // spre sud: dedesubt
    [InlineData(90, 2000, 4000, 1000, 5400)]    // spre vest: la stânga
    [InlineData(270, 4000, 4000, 1000, 5400)]   // spre est: la dreapta
    public void TheFrontOfARackIsOnItsFacingSide(int rotation, int x, int z, int length, int width) =>
        Assert.Equal(new Area(x, z, length, width), (Rack("A") with { Rotation = rotation }).Front(1000));

    [Fact]
    public async Task DocksStayOnTheirWallAndApart()
    {
        var layout = Pair() with
        {
            Docks =
            [
                new Dock { Id = "d1", Number = 1, Wall = "E", Offset = 5_000, Width = 3_500 },
                new Dock { Id = "d2", Number = 2, Wall = "E", Offset = 7_000, Width = 3_500 },
                new Dock { Id = "d3", Number = 3, Wall = "N", Offset = 29_500, Width = 3_500 },
            ],
        };

        var errors = Errors(await validator.ForPublishAsync(layout));

        Assert.Equal([("Docks[0]", "Rampele 1 și 2 se suprapun."), ("Docks[2]", "Ușa rampei 3 iese din perete.")], errors);
    }

    // ---------- configurația de pornire ----------

    [Fact]
    public async Task TheStartingLayoutReproducesTheLocationsOfTodayAndCanBePublishedAsItIs()
    {
        var today = new[]
        {
            Location.Rack("A", 1, 1), Location.Rack("A", 1, 2), Location.Rack("A", 3, 1), // A-02 lipsește
            Location.Rack("B", 4, 2), Location.Rack("C", 1, 1), Location.Receiving(),
        };

        var layout = LayoutBootstrap.From(today);

        Assert.Equal(["A", "B", "C"], layout.Racks.Select(r => r.Row));
        Assert.True(LayoutLocations.Change(layout, today, []).IsEmpty);
        Assert.Equal(
            today.Where(l => l.IsRack).Select(l => l.Code).Order(StringComparer.Ordinal),
            LayoutLocations.Of(layout).Select(l => l.Code).Order(StringComparer.Ordinal));
        Assert.Equal([1, 2, 3, 4], layout.Docks.Select(d => d.Number));
        var result = await validator.ForPublishAsync(layout);
        Assert.True(result.IsValid, string.Join("\n", result.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}")));
    }

    // ---------- ciorna și publicarea ----------

    [Fact]
    public async Task UntilSavedTheDraftIsTheStartingLayoutThenEachSaveRaisesTheRevision()
    {
        await warehouse.SaveLocationAsync(Location.Rack("A", 1, 1));

        var start = await service.DraftAsync();
        Assert.Equal((0, "A"), (start.Revision, Assert.Single(start.Layout.Racks).Row));

        var (first, issues) = await service.SaveDraftAsync(Pair(), 0);
        Assert.Equal((1, "Dan Test", Now), (first.Revision, first.SavedBy, first.SavedAt));
        Assert.Empty(issues);
        Assert.Equal(2, (await service.SaveDraftAsync(Pair(), 1)).Draft.Revision);

        // a doua fereastră, cu revizia veche
        await Assert.ThrowsAsync<ConcurrentChangeException>(() => service.SaveDraftAsync(Pair(), 1));
        Assert.Equal(2, (await service.DraftAsync()).Revision);
    }

    [Fact]
    public async Task ADraftIsSavedWhilePlacementIsUnfinishedButNotWithABrokenStructure()
    {
        var overlapping = Hall(Rack("A"), Rack("B"));
        var (draft, issues) = await service.SaveDraftAsync(overlapping, 0);
        Assert.Equal(1, draft.Revision);
        Assert.Contains(issues, issue => issue.Message == "Rândul A se suprapune cu rândul B.");

        var broken = Hall(Rack("A"), Rack("A") with { Id = "other" });
        var refused = await Assert.ThrowsAsync<InvalidLayoutException>(() => service.SaveDraftAsync(broken, 1));
        Assert.Equal("Ciorna nu s-a salvat: Rândul A apare de două ori.", refused.Message);
        Assert.Equal(("Racks[1]", "Rândul A apare de două ori."), (refused.Issues[0].Field, refused.Issues[0].Message));
        Assert.Equal(1, (await service.DraftAsync()).Revision);
    }

    [Fact]
    public async Task PublishingMakesTheNewLocationsRemovesTheEmptyOnesAndKeepsBlockedOnes()
    {
        await warehouse.SaveLocationAsync(Location.Rack("A", 1, 1).Block("Grindă îndoită"));
        await warehouse.SaveLocationAsync(Location.Rack("Z", 1, 1)); // rândul Z nu mai e în configurație

        var preview = await service.PreviewAsync(Pair());
        Assert.True(preview.CanPublish);
        Assert.Equal((11, 1, 1), (preview.Change.Added.Count, preview.Change.Removed.Count, preview.Change.Kept));

        await service.SaveDraftAsync(Pair(), 0);
        var version = await service.PublishAsync(1);

        Assert.Equal((1, 12, "Dan Test"), (version.Number, version.Locations, version.PublishedBy));
        var locations = await warehouse.LocationsAsync();
        Assert.Equal(12 + 2, locations.Count); // cu recepția și expedierea
        Assert.Equal("Grindă îndoită", locations.Single(l => l.Code == "A-01-1").BlockedReason);
        Assert.DoesNotContain(locations, l => l.Code == "Z-01-1");
        Assert.Contains(locations, l => l.IsReceiving);
        Assert.Contains(locations, l => l.IsDispatch);

        Assert.Equal(1, store.Holds);
        Assert.Equal(["Z-01-1"], warehouse.LocationLocks.Single());
        var entry = Assert.Single(history.All);
        Assert.Equal((HistoryAction.LayoutPublished, "v1", "12 locații · 11 noi, 1 scoasă"), (entry.Action, entry.Subject, entry.Description()));
        Assert.Equal(version.Layout.ToJson(), (await service.CurrentAsync()).ToJson());
    }

    [Fact]
    public async Task ALocationWithGoodsIsNotRemovedAndNothingIsPublished()
    {
        await warehouse.SaveLocationAsync(Location.Receiving());
        await warehouse.SaveLocationAsync(Location.Rack("Z", 1, 1));
        await warehouse.RecordAsync(new StockMove(Now, MoveKind.Receipt, "SKU-1", "Tricouri", "BUC", 10, null, Location.ReceivingCode, "AVZ-1", "Ana"));
        await stock.PutawayAsync("SKU-1", 4, "Z-01-1");

        await service.SaveDraftAsync(Pair(), 0);
        var refused = await Assert.ThrowsAsync<InvalidLayoutException>(() => service.PublishAsync(1));

        Assert.Equal("Configurația nu s-a publicat: locațiile scoase Z-01-1 au încă marfă. Mut-o întâi pe alte rafturi.", refused.Message);
        var inUse = Assert.Single(refused.InUse);
        Assert.Equal(("Z-01-1", "SKU-1", 4m), (inUse.Code, inUse.Stock[0].ProductCode, inUse.Stock[0].Quantity));
        Assert.Contains(await warehouse.LocationsAsync(), l => l.Code == "Z-01-1");
        Assert.DoesNotContain(await warehouse.LocationsAsync(), l => l.Code == "A-01-1");
        Assert.Null(await store.PublishedAsync());
        Assert.False((await service.PreviewAsync(Pair())).CanPublish);
    }

    [Fact]
    public async Task OnlyTheSeenRevisionOfAValidDraftIsPublished()
    {
        await Assert.ThrowsAsync<InvalidLayoutException>(() => service.PublishAsync(0)); // nu e ciornă

        await service.SaveDraftAsync(Hall(Rack("A"), Rack("B")), 0); // se suprapun
        var invalid = await Assert.ThrowsAsync<InvalidLayoutException>(() => service.PublishAsync(1));
        Assert.Equal("Configurația nu s-a publicat: Rândul A se suprapune cu rândul B.", invalid.Message);

        await service.SaveDraftAsync(Pair(), 1);
        await Assert.ThrowsAsync<ConcurrentChangeException>(() => service.PublishAsync(1)); // pagina a văzut revizia 1, ciorna e la 2
        Assert.Empty(await warehouse.LocationsAsync());
        Assert.Equal(1, (await service.PublishAsync(2)).Number);
    }

    [Fact]
    public async Task TheInboundDocksAreThoseOfThePublishedVersion()
    {
        var docks = new LayoutDocks(store);
        Assert.Equal([1, 2, 3, 4], await docks.NumbersAsync()); // fără versiune: cele de pornire

        var two = Pair() with
        {
            Docks = [new Dock { Id = "d7", Number = 7, Wall = "E", Offset = 9_000, Width = 3_500 }, .. Pair().Docks],
        };
        await service.SaveDraftAsync(two, 0);
        Assert.Equal([1, 2, 3, 4], await docks.NumbersAsync()); // ciorna nu contează încă

        await service.PublishAsync(1);
        Assert.Equal([1, 7], await docks.NumbersAsync());
    }

    [Fact]
    public async Task AnOlderVersionGoesBackIntoTheDraft()
    {
        await service.SaveDraftAsync(Pair(), 0);
        await service.PublishAsync(1);
        var bigger = Pair() with { Racks = [.. Pair().Racks, Rack("C") with { Z = 12_000 }] };
        await service.SaveDraftAsync(bigger, 1);
        await service.PublishAsync(2);

        Assert.Equal([2, 1], (await service.VersionsAsync()).Select(v => v.Number));
        var draft = await service.RestoreAsync(1, 2);
        Assert.Equal((3, 2), (draft.Revision, draft.Layout.Racks.Count));
        await Assert.ThrowsAsync<InvalidLayoutException>(() => service.RestoreAsync(9, 3));
    }

    [Fact]
    public async Task PutawayHoldsItsRackSoAPublicationCannotRemoveItMeanwhile()
    {
        await warehouse.SaveLocationAsync(Location.Receiving());
        await warehouse.SaveLocationAsync(Location.Rack("A", 1, 1));
        await warehouse.RecordAsync(new StockMove(Now, MoveKind.Receipt, "SKU-1", "Tricouri", "BUC", 10, null, Location.ReceivingCode, "AVZ-1", "Ana"));

        await stock.PutawayAsync("SKU-1", 4, "A-01-1");

        Assert.Equal(["A-01-1"], warehouse.LocationLocks.Single());
    }

    // ---------- depozitul de test ----------

    /// <summary>Hala de 30 × 20 m, cu stâlpi la 7,7 m, cu rafturile date.</summary>
    private static WarehouseLayout Hall(params Rack[] racks) => new()
    {
        Building = new Building(30_000, 20_000, 8_000),
        Racks = racks,
    };

    /// <summary>
    /// Un raft de 3 coloane de 1,8 m × 2 niveluri, adânc de 1 m, cu colțul la (3 m, 4 m), cu fața
    /// spre nord.
    /// </summary>
    private static Rack Rack(string row, int bays = 3, int levels = 2) => new()
    {
        Id = $"rack-{row}",
        Row = row,
        X = 3_000,
        Z = 4_000,
        Rotation = 0,
        Depth = 1_000,
        Height = 3_500,
        Numbering = RackType.Reverse,
        Bays = [.. Enumerable.Repeat(new Bay(1_800), bays)],
        Levels = [.. Enumerable.Range(0, levels).Select(l => new RackLevel(150 + (l * 1_500)))],
    };

    /// <summary>Rândurile A (fața spre nord) și B (spre sud), spate în spate, cu culoarele libere în față, și rampa 1 pe est.</summary>
    private static WarehouseLayout Pair() => Hall(Rack("A"), Rack("B") with { Z = 5_000, Rotation = 180, Numbering = RackType.Forward }) with
    {
        Zones = [new Zone { Id = "rec", Kind = "receiving", Name = "RECEPȚIE", X = 20_000, Z = 1_000, Length = 6_000, Width = 5_000 }],
        Docks = [new Dock { Id = "d1", Number = 1, Wall = "E", Offset = 5_000, Width = 3_500 }],
    };

    private static List<(string Field, string Message)> Errors(FluentValidation.Results.ValidationResult result) =>
        [.. result.Errors.Select(error => (error.PropertyName, error.ErrorMessage))];
}
