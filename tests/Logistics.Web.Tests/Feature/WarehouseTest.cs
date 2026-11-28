using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Depozitul, prin HTTP: marfa recepționată la
/// Sosiri intră în zona de recepție, se depozitează pe un raft (cel sugerat), iar mișcările
/// rămân în registru; locațiile blocate nu primesc marfă; marfa uitată în recepție apare la
/// „De rezolvat”. Și listele Stoc, Depozitare și Mișcări, harta locațiilor și etichetele lor;
/// Culegerea e în <see cref="PickingTest"/>.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class WarehouseTest(TestDatabase database) : IAsyncLifetime
{
    // recepțiile se fac la 13:50
    private readonly TestApp app = new(start: new DateTime(2026, 11, 18, 13, 50, 0));

    private TestBrowser browser = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        foreach (var location in new[] { Location.Rack("A", 1, 1), Location.Rack("A", 1, 2), Location.Rack("B", 4, 2), Location.Receiving() })
        {
            await warehouse.SaveLocationAsync(location);
        }
        browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task ReceivedGoodsArePutAwayOnTheSuggestedRack()
    {
        await ReceiveAsync("AVZ-7781", ("SKU-1", 96, 2), ("SKU-2", 30, 0));

        Assert.Equal(94, await QuantityAsync("RECEPTIE", "SKU-1")); // fără cele deteriorate
        Assert.Contains("SKU-1", Codes(await browser.GetJsonAsync("/api/stock")));
        var waiting = Waiting(await browser.GetJsonAsync("/api/stock/putaway"), "SKU-1");
        Assert.Equal(("Tricouri din bumbac", 94m, "BUC", "A-01-1"), (Text(waiting, "productName"), waiting["quantity"]!.GetValue<decimal>(), Text(waiting, "unit"), Text(waiting, "suggested")));
        Assert.Null(waiting["room"]); // încape tot
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.Equal("A-01-1", (await scope.ServiceProvider.GetRequiredService<WarehouseService>().SuggestAsync("SKU-1"))?.Code);
        }

        Assert.Equal("Scrie cantitatea ca număr.", await RefusedAsync("/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = null, ["location"] = "A-01-1" }));
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = "tot", ["location"] = "A-01-1" })).Status);
        await RefusedAsync("/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 95, ["location"] = "A-01-1" }); // mai mult decât e
        var put = await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 94, ["location"] = " a-01-1 " });
        Assert.Equal("""{"move":{"product":"SKU-1","quantity":94,"unit":"BUC","to":"A-01-1"}}""", put.Text);

        Assert.Equal(94, await QuantityAsync("A-01-1", "SKU-1"));
        Assert.Equal(0, await QuantityAsync("RECEPTIE", "SKU-1"));
        Assert.Equal([("A-01-1", 94m)], Racks(Product(await browser.GetJsonAsync("/api/stock"), "SKU-1")));
        var moves = await browser.GetJsonAsync("/api/warehouse/moves?date=2026-11-18");
        Assert.Equal(["Depozitare", "Intrare din recepție", "Intrare din recepție"], Moves(moves, "kindTitle"));
        var (start, end) = RomanianClock.Day(new DateOnly(2026, 11, 18));
        Assert.Equal(
            """[{"kind":"receipt"},{"kind":"receipt"},{"kind":"putaway"}]""",
            (await database.RowsAsync(db => db.StockMoves.Where(m => m.At >= start && m.At < end).OrderBy(m => m.Id).Select(m => new { m.Kind }))).ToJsonString());
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(h => h.Action == "stock.putaway" && h.Subject == "SKU-1" && h.UserName == "Ana Test")));
    }

    [Fact]
    public async Task GoodsMoveBetweenRacksAndTheMovesShowIt()
    {
        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));
        await PutAsync("SKU-1", 10, "A-01-1");

        // raftul sugerat nu e cel de pe care se mută
        Assert.Equal("""{"location":"A-01-2","room":null}""", (await browser.JsonAsync(HttpMethod.Get, "/api/stock/suggest?product=SKU-1&except=A-01-1")).Text); // fără fișă: nu se știe cât încape
        var moved = await browser.JsonAsync(HttpMethod.Post, "/api/stock/relocate", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 4, ["from"] = "a-01-1", ["to"] = " b-04-2 " });
        Assert.Equal("""{"move":{"product":"SKU-1","quantity":4,"unit":"BUC","from":"A-01-1","to":"B-04-2"}}""", moved.Text);
        Assert.Equal((6, 4), (await QuantityAsync("A-01-1", "SKU-1"), await QuantityAsync("B-04-2", "SKU-1")));
        Assert.Equal(
            "Alege alt raft decât cel de pe care muți.",
            await RefusedAsync("/api/stock/relocate", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 1, ["from"] = "A-01-1", ["to"] = "A-01-1" }));

        var moves = await browser.GetJsonAsync("/api/warehouse/moves?date=2026-11-18&kind=relocate");
        Assert.Equal(["Mutare între rafturi"], Moves(moves, "kindTitle"));
        Assert.Equal(["A-01-1 → B-04-2"], Moves(moves, "route"));

        // pe hartă, „Mută” pleacă de la ce a rămas pe raft, ca număr
        var rest = (await LocationsMap.CellAsync(browser, "A-01-1"))["products"]![0]!;
        Assert.Equal(("SKU-1", 6m, "BUC"), (rest["code"]!.GetValue<string>(), rest["quantity"]!.GetValue<decimal>(), rest["unit"]!.GetValue<string>()));
    }

    [Fact]
    public async Task TheLocationsMapShowsEachRowByLevelAndWhatIsOnTheRacks()
    {
        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));
        await PutAsync("SKU-1", 10, "B-04-2");

        // rândul A: coloana 1, cu nivelurile de sus în jos; rândul B: coloana 4, doar cu nivelul 2; fără recepție
        var map = await browser.GetJsonAsync("/api/warehouse/locations");
        Assert.Equal(
            [("A", "1", "2,1"), ("B", "4", "2")],
            map["rows"]!.AsArray().Select(r => (r!["name"]!.GetValue<string>(), Numbers(r["columns"]!), Numbers(r["levels"]!, "level"))));
        Assert.Equal(4, LocationsMap.Cell(map, "B-04-2")["column"]!.GetValue<int>());
        Assert.Null(map["rows"]![0]!["type"]); // fără configurație publicată, felul raftului nu se știe
        Assert.Equal(("Liberă", "", null), LocationsMap.State(LocationsMap.Cell(map, "A-01-1")));
        var used = LocationsMap.Cell(map, "B-04-2");
        Assert.Equal(("Ocupată", "accent", null), LocationsMap.State(used));
        Assert.Equal(("SKU-1", "Tricouri din bumbac", 10m), (used["preview"]!.GetValue<string>(), used["products"]![0]!["name"]!.GetValue<string>(), used["products"]![0]!["quantity"]!.GetValue<decimal>()));
        Assert.Equal((0, ""), (map["blocked"]!.GetValue<int>(), map["query"]!.GetValue<string>()));
        Assert.Empty(map["results"]!.AsArray());

        // căutarea: după codul raftului sau după produs (codul, numele), fără să conteze literele mari
        Assert.Equal(["A-01-1", "A-01-2"], await FoundAsync("a-01"));
        Assert.Equal(["B-04-2"], await FoundAsync("sku-1"));
        Assert.Equal(["B-04-2"], await FoundAsync("BUMBAC"));
        Assert.Empty(await FoundAsync("nimic"));
        var found = await browser.GetJsonAsync("/api/warehouse/locations?q=%20bumbac%20");
        Assert.Equal(("bumbac", "SKU-1"), (found["query"]!.GetValue<string>(), found["results"]![0]!["preview"]!.GetValue<string>()));

        // o coloană fără un nivel: pe nivelul acela, rândul n-are locație în ea
        await app.Services.GetRequiredService<IWarehouseRepository>().SaveLocationAsync(Location.Rack("A", 2, 1));
        var levels = (await browser.GetJsonAsync("/api/warehouse/locations"))["rows"]![0]!["levels"]!.AsArray();
        Assert.Equal(
            ["A-01-2", "A-01-1,A-02-1"],
            levels.Select(level => string.Join(',', level!["cells"]!.AsArray().Select(c => c!["code"]!.GetValue<string>()))));
    }

    [Fact]
    public async Task LocationLabelsPrintWithTheirCodeInTheQr()
    {
        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));
        await PutAsync("SKU-1", 10, "B-04-2");

        // toate: rafturile, în ordinea codurilor, apoi recepția (o zonă, fără rând)
        var all = (await browser.GetJsonAsync("/api/warehouse/labels"))["labels"]!.AsArray();
        Assert.Equal(["A-01-1", "A-01-2", "B-04-2", "RECEPTIE"], all.Select(l => l!["code"]!.GetValue<string>()));
        var place = all[2]!["place"]!;
        Assert.Equal(("B", 4, 2, "coloana"), (place["row"]!.GetValue<string>(), place["column"]!.GetValue<int>(), place["level"]!.GetValue<int>(), place["columnWord"]!.GetValue<string>()));
        Assert.StartsWith("<svg", all[2]!["qr"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("Recepție", all[3]!["title"]!.GetValue<string>());
        Assert.Null(all[3]!["place"]);

        Assert.Equal(["A-01-1", "A-01-2"], await LabelsAsync("rows=A"));
        Assert.Equal(["A-01-2", "B-04-2"], await LabelsAsync("codes=a-01-2,B-04-2"));
        Assert.Equal(["B-04-2"], await LabelsAsync("q=sku-1")); // raftul cu produsul căutat
        var none = await browser.JsonAsync(HttpMethod.Get, "/api/warehouse/labels?q=nimic");
        Assert.Equal((HttpStatusCode.NotFound, "Nicio locație pentru „nimic”."), (none.Status, none.Body!["detail"]!.GetValue<string>()));

        // plăcuțele rândurilor: coloanele, nivelurile și câte locații
        var signs = (await browser.GetJsonAsync("/api/warehouse/labels/rows"))["signs"]!.AsArray();
        Assert.Equal(
            [("A", 1, 1, 2, 2), ("B", 4, 4, 1, 1)],
            signs.Select(s => (s!["row"]!.GetValue<string>(), s["firstColumn"]!.GetValue<int>(), s["lastColumn"]!.GetValue<int>(), s["levels"]!.GetValue<int>(), s["locations"]!.GetValue<int>())));
        Assert.Equal(["B"], (await browser.GetJsonAsync("/api/warehouse/labels/rows?rows=b"))["signs"]!.AsArray().Select(s => s!["row"]!.GetValue<string>()));
    }

    [Fact]
    public async Task ABlockedLocationTakesNothingUntilUnblocked()
    {
        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));

        await RefusedAsync("/api/locations/B-04-2/block", new JsonObject { ["reason"] = "" });
        Assert.Equal(
            """{"location":{"code":"B-04-2","blocked":"Raft deteriorat"}}""",
            (await browser.JsonAsync(HttpMethod.Post, "/api/locations/B-04-2/block", new JsonObject { ["reason"] = "Raft deteriorat" })).Text);
        var map = await browser.GetJsonAsync("/api/warehouse/locations");
        Assert.Equal(("Blocată", "danger", "Raft deteriorat"), LocationsMap.State(LocationsMap.Cell(map, "B-04-2")));
        Assert.Equal(1, map["blocked"]!.GetValue<int>());
        Assert.Equal(
            "Locația B-04-2 e blocată: Raft deteriorat.",
            await RefusedAsync("/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 10, ["location"] = "B-04-2" }));

        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/locations/B-04-2/unblock")).Status);
        await RefusedAsync("/api/locations/B-04-2/unblock", null);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 10, ["location"] = "B-04-2" })).Status);
    }

    [Fact]
    public async Task GoodsForgottenInReceivingNeedSomeoneAndCanBeFound()
    {
        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0)); // recepționată la 13:50
        await browser.JsonAsync(HttpMethod.Post, "/api/locations/B-04-2/block", new JsonObject { ["reason"] = "Inventar în curs" });

        app.Clock.Advance(TimeSpan.FromMinutes(70)); // 15:00
        var items = await AttentionAsync();
        Assert.False(items.ContainsKey("warehouse.putaway"), "sub două ore: încă normal");
        Assert.Equal(("info", "Locația B-04-2 e blocată", "Inventar în curs."), (Text(items["warehouse.blocked"], "severity"), Text(items["warehouse.blocked"], "title"), Text(items["warehouse.blocked"], "detail")));

        app.Clock.Advance(TimeSpan.FromMinutes(60)); // 16:00
        var waiting = (await AttentionAsync())["warehouse.putaway"];
        Assert.Equal(
            ("warning", "Tricouri din bumbac așteaptă depozitarea", "warehouse/putaway", "În zona de recepție de peste 2 ore; cel mai vechi de la 18.11, 13:50."),
            (Text(waiting, "severity"), Text(waiting, "title"), Text(waiting, "url"), Text(waiting, "detail")));

        var product = await StockHitAsync("sku-1");
        Assert.Equal(("SKU-1", "warehouse?q=SKU-1", "Tricouri din bumbac · recepție", "10 BUC"), (Text(product, "title"), Text(product, "url"), Text(product, "detail"), Text(product, "hint")));
        var rack = await StockHitAsync("b-04");
        Assert.Equal(("B-04-2", "warehouse/locations?q=B-04-2", "Locație", "blocată"), (Text(rack, "title"), Text(rack, "url"), Text(rack, "detail"), Text(rack, "hint")));
    }

    [Fact]
    public async Task TheStockPageAddsUpEachProduct()
    {
        var empty = await browser.GetJsonAsync("/api/stock");
        Assert.Equal((0, 0), (empty["total"]!.GetValue<int>(), empty["found"]!.GetValue<int>()));

        await ReceiveAsync("AVZ-7781", ("SKU-1", 96, 2), ("SKU-2", 30, 0));
        await PutAsync("SKU-1", 50, "A-01-1");
        await PutAsync("SKU-1", 20, "B-04-2");

        var stock = await browser.GetJsonAsync("/api/stock");
        Assert.Equal((2, 2, 1, 50), (stock["found"]!.GetValue<int>(), stock["total"]!.GetValue<int>(), stock["page"]!.GetValue<int>(), stock["perPage"]!.GetValue<int>()));
        var shirts = Product(stock, "SKU-1");
        Assert.Equal(("Tricouri din bumbac", "BUC"), (Text(shirts, "name"), Text(shirts, "unit")));
        Assert.Equal((94m, 24m, 0m), (shirts["total"]!.GetValue<decimal>(), shirts["receiving"]!.GetValue<decimal>(), shirts["dispatch"]!.GetValue<decimal>()));
        Assert.Equal([("A-01-1", 50m), ("B-04-2", 20m)], Racks(shirts)); // recepția nu e un raft
        Assert.Null(shirts["expiry"]); // fără dată de expirare
        var towels = Product(stock, "SKU-2");
        Assert.Equal((30m, 30m), (towels["total"]!.GetValue<decimal>(), towels["receiving"]!.GetValue<decimal>())); // toate în recepție
        Assert.Empty(Racks(towels));

        // căutarea: codul, denumirea sau raftul, fără diacritice
        var byRack = await browser.GetJsonAsync("/api/stock?q=+b-04+");
        Assert.Equal(["SKU-1"], Codes(byRack));
        Assert.Equal((1, 2), (byRack["found"]!.GetValue<int>(), byRack["total"]!.GetValue<int>()));
        Assert.Equal(["SKU-2"], Codes(await browser.GetJsonAsync("/api/stock?q=prosoape")));
        Assert.Empty(Codes(await browser.GetJsonAsync("/api/stock?q=nimic")));
    }

    [Fact]
    public async Task WithoutAnAccountTheStockIs401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/stock")).Status);
    }

    [Fact]
    public async Task ThePutawayPageSuggestsAFreeRack()
    {
        var empty = await browser.GetJsonAsync("/api/stock/putaway");
        Assert.Equal((0, 0), (empty["total"]!.GetValue<int>(), empty["found"]!.GetValue<int>()));

        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));
        var one = await browser.GetJsonAsync("/api/stock/putaway");
        Assert.Equal(1, one["total"]!.GetValue<int>());
        var shirts = Waiting(one, "SKU-1");
        Assert.Equal((10m, At("2026-11-18 13:50:00")), (shirts["quantity"]!.GetValue<decimal>(), shirts["since"]!.GetValue<DateTimeOffset>()));
        Assert.Contains("A-01-1", one["racks"]!.AsArray().Select(r => r!.GetValue<string>())); // rafturile în care se poate pune

        foreach (var code in new[] { "A-01-1", "A-01-2", "B-04-2" })
        {
            await browser.JsonAsync(HttpMethod.Post, $"/api/locations/{code}/block", new JsonObject { ["reason"] = "Inventar" });
        }
        await ReceiveAsync("AVZ-2", ("SKU-2", 5, 0));
        var none = await browser.GetJsonAsync("/api/stock/putaway");
        Assert.Equal(2, none["total"]!.GetValue<int>());
        Assert.Null(Waiting(none, "SKU-1")["suggested"]); // niciun raft liber
        Assert.Empty(none["racks"]!.AsArray()); // rafturile blocate nu se oferă

        var filtered = await browser.GetJsonAsync("/api/stock/putaway?q=tr%C3%ADCOURI");
        Assert.Equal(["SKU-1"], filtered["items"]!.AsArray().Select(i => Text(i, "productCode")));
        Assert.Equal((1, 2), (filtered["found"]!.GetValue<int>(), filtered["total"]!.GetValue<int>()));
        Assert.Empty((await browser.GetJsonAsync("/api/stock/putaway?q=nimic"))["items"]!.AsArray());
    }

    [Fact]
    public async Task TheMovesPageIsTheStockLogOfTheDay()
    {
        await ReceiveAsync("AVZ-7781", ("SKU-1", 96, 2));
        app.Clock.Advance(TimeSpan.FromMinutes(10));
        await PutAsync("SKU-1", 94, "A-01-1");

        // registrul zilei (fără zi, azi), cele mai noi întâi, cu traseul, documentul și operatorul fiecărei mișcări
        var moves = await browser.GetJsonAsync("/api/warehouse/moves");
        Assert.Equal(("2026-11-18", 2, 2), (moves["date"]!.GetValue<string>(), moves["total"]!.GetValue<int>(), moves["found"]!.GetValue<int>()));
        Assert.Equal(["Depozitare", "Intrare din recepție"], Moves(moves, "kindTitle"));
        Assert.Equal(["14:00", "13:50"], moves["moves"]!.AsArray().Select(m => m!["at"]!.GetValue<DateTimeOffset>().ToString("HH:mm", CultureInfo.InvariantCulture)));
        Assert.Equal([94m, 94m], moves["moves"]!.AsArray().Select(m => m!["quantity"]!.GetValue<decimal>()));
        Assert.Equal(["BUC", "BUC"], Moves(moves, "unit"));
        Assert.Equal(["Recepție → A-01-1", "Exterior → Recepție"], Moves(moves, "route"));
        Assert.Contains("AVZ-7781", Moves(moves, "reference"));
        Assert.Equal(["Ana Test", "Ana Test"], Moves(moves, "user"));

        // tipul și căutarea (fără diacritice, spații și cratime): câte s-au găsit din câte are ziua
        var filtered = await browser.GetJsonAsync("/api/warehouse/moves?date=2026-11-18&kind=putaway&q=a011");
        Assert.Equal((1, 2), (filtered["found"]!.GetValue<int>(), filtered["total"]!.GetValue<int>()));
        Assert.Equal(["Depozitare"], Moves(filtered, "kindTitle"));
        Assert.Equal(0, (await browser.GetJsonAsync("/api/warehouse/moves?kind=pick"))["found"]!.GetValue<int>());
        Assert.Equal(0, (await browser.GetJsonAsync("/api/warehouse/moves?date=2026-11-17"))["total"]!.GetValue<int>());
        await app.Services.GetRequiredService<IWarehouseRepository>().RecordAsync(new StockMove(
            At("2026-11-17 09:00:00"), MoveKind.Receipt, "SKU-9", "Halate", "BUC", 1, null, Location.ReceivingCode, "AVZ-9", "Ana Test"));
        Assert.Equal(1, (await browser.GetJsonAsync("/api/warehouse/moves?date=2026-11-17"))["total"]!.GetValue<int>());
    }

    // un câmp al fiecărei mișcări din răspunsul GET /api/warehouse/moves
    private static JsonNode Waiting(JsonNode putaway, string code) => putaway["items"]!.AsArray().Single(i => i!["productCode"]!.GetValue<string>() == code)!;

    private static List<string> Codes(JsonNode stock) => [.. stock["products"]!.AsArray().Select(p => p!["code"]!.GetValue<string>())];

    private static JsonNode Product(JsonNode stock, string code) => stock["products"]!.AsArray().Single(p => p!["code"]!.GetValue<string>() == code)!;

    /// <summary>Rafturile unui produs, în ordinea locațiilor: codul și cât e pe fiecare.</summary>
    private static List<(string, decimal)> Racks(JsonNode product) =>
        [.. product["racks"]!.AsArray().Select(r => (r!["code"]!.GetValue<string>(), r["quantity"]!.GetValue<decimal>()))];

    private static List<string> Moves(JsonNode page, string field) => [.. page["moves"]!.AsArray().Select(m => m![field]!.ToString())];

    /// <summary>Numerele dintr-o listă (sau câmpul dat al fiecărui element), despărțite prin virgulă.</summary>
    private static string Numbers(JsonNode list, string? field = null) =>
        string.Join(',', list.AsArray().Select(item => (field is null ? item : item![field])!.GetValue<int>()));

    /// <summary>Locațiile găsite pe hartă la căutarea dată.</summary>
    private async Task<List<string>> FoundAsync(string query) =>
        [.. (await browser.GetJsonAsync($"/api/warehouse/locations?q={Uri.EscapeDataString(query)}"))["results"]!.AsArray().Select(c => c!["code"]!.GetValue<string>())];

    /// <summary>Codurile etichetelor alese de query (<c>rows=A</c>, <c>codes=…</c>, <c>q=…</c>).</summary>
    private async Task<List<string>> LabelsAsync(string query) =>
        [.. (await browser.GetJsonAsync($"/api/warehouse/labels?{query}"))["labels"]!.AsArray().Select(l => l!["code"]!.GetValue<string>())];

    private async Task PutAsync(string product, double quantity, string location)
    {
        var put = await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = product, ["quantity"] = quantity, ["location"] = location });
        Assert.True(put.Status == HttpStatusCode.OK, put.Text);
    }

    // o sosire trecută prin poartă, rampă și recepție (prin API), la ora ceasului
    private async Task ReceiveAsync(string number, params (string Code, int Received, int Damaged)[] counts)
    {
        var arrival = await app.Services.GetRequiredService<IArrivalRepository>().SaveAsync(Arrival.Announce(
            number, "Textil Prod SRL", null, At("2026-11-18 13:00:00"), 60, 1, null,
            [.. counts.Select(c => new ArrivalLine(c.Code, c.Code == "SKU-1" ? "Tricouri din bumbac" : "Prosoape din bumbac", "BUC", 100))],
            At("2026-11-17 15:00:00")));
        var id = arrival.Id!.Value;

        foreach (var (step, body) in new (string, JsonNode?)[]
        {
            ("check-in", new JsonObject { ["plate"] = "B 1 ABC" }),
            ("dock", new JsonObject { ["dock"] = 1 }),
            ("receive", new JsonObject
            {
                ["lines"] = new JsonObject(counts.Select(c => KeyValuePair.Create(c.Code, (JsonNode?)new JsonObject { ["received"] = c.Received, ["damaged"] = c.Damaged }))),
            }),
        })
        {
            var answer = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/{step}", body);
            Assert.True(answer.Status == HttpStatusCode.OK, $"{step}: {answer.Text}");
        }
    }

    private Task<decimal> QuantityAsync(string location, string product) =>
        database.QueryAsync(db => db.Stock.Where(s => s.Location == location && s.ProductCode == product).SumAsync(s => s.Quantity));

    private async Task<string> RefusedAsync(string path, JsonNode? body)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, path, body);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);

        return answer.Body!["detail"]!.GetValue<string>();
    }

    private async Task<Dictionary<string, JsonNode?>> AttentionAsync() =>
        (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().ToDictionary(i => i!["key"]!.GetValue<string>(), i => i);

    private async Task<JsonNode?> StockHitAsync(string query) =>
        (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=" + Uri.EscapeDataString(query))).Body!["groups"]!.AsArray()
            .Single(g => g!["title"]!.GetValue<string>() == "Stoc")!["hits"]![0];

    private static string Text(JsonNode? item, string field) => item![field]!.GetValue<string>();

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture));
}
