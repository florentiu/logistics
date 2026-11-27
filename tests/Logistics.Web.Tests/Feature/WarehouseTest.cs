using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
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
/// „De rezolvat”. Fără modulul Depozit, recepția nu face stoc și paginile nu există. Și paginile
/// Stoc, Depozitare, Locații și Mișcări; Culegerea e în <see cref="PickingTest"/>.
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
        Assert.Contains(
            "data-product=\"SKU-1\" data-name=\"Tricouri din bumbac\" data-quantity=\"94\" data-unit=\"BUC\" data-suggested=\"A-01-1\"",
            await PageAsync("/warehouse/putaway"),
            StringComparison.Ordinal);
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
    public async Task GoodsMoveBetweenRacksAndTheMovesPageShowsIt()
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
        Assert.Contains("&quot;amount&quot;:6", await PageAsync("/warehouse/locations"), StringComparison.Ordinal); // „Mută” are cantitatea ca număr
    }

    [Fact]
    public async Task LocationLabelsPrintWithTheirCodeInTheQr()
    {
        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));
        await PutAsync("SKU-1", 10, "B-04-2");

        var all = await PageAsync("/warehouse/labels");
        Assert.Contains("4 etichete", all, StringComparison.Ordinal); // A-01-1, A-01-2, B-04-2 și recepția
        Assert.Contains("@page { size: 210mm 297mm; margin: 0; }", all, StringComparison.Ordinal);
        Assert.Contains("<div class=\"code\">B-04-2</div>", all, StringComparison.Ordinal);
        Assert.Contains("<div class=\"code\">RECEPȚIE</div>", all, StringComparison.Ordinal);
        Assert.Contains("title=\"B-04-2\"><svg", all, StringComparison.Ordinal);

        var row = await PageAsync("/warehouse/labels?rows=A&format=roll");
        Assert.Contains("2 etichete", row, StringComparison.Ordinal);
        Assert.Contains("@page { size: 100mm 50mm; margin: 0; }", row, StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse/labels?rows=A&amp;format=a4\"", row, StringComparison.Ordinal); // același rând, alt format

        var found = await PageAsync("/warehouse/labels?q=sku-1");
        Assert.Contains("o etichetă", found, StringComparison.Ordinal); // raftul cu produsul căutat
        Assert.Contains("<div class=\"code\">B-04-2</div>", found, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/warehouse/labels?q=nimic")).StatusCode);

        var signs = await PageAsync("/warehouse/labels?format=rows");
        Assert.Contains("2 plăcuțe de rând", signs, StringComparison.Ordinal);
        Assert.Contains("<div class=\"row\">A</div>", signs, StringComparison.Ordinal);

        var locations = await PageAsync("/warehouse/locations");
        Assert.Contains("href=\"/warehouse/labels?rows=A\" target=\"_blank\"", locations, StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse/labels\" target=\"_blank\"", locations, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABlockedLocationTakesNothingUntilUnblocked()
    {
        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));

        await RefusedAsync("/api/locations/B-04-2/block", new JsonObject { ["reason"] = "" });
        Assert.Equal(
            """{"location":{"code":"B-04-2","blocked":"Raft deteriorat"}}""",
            (await browser.JsonAsync(HttpMethod.Post, "/api/locations/B-04-2/block", new JsonObject { ["reason"] = "Raft deteriorat" })).Text);
        Assert.Contains("Raft deteriorat", await PageAsync("/warehouse/locations"), StringComparison.Ordinal);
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
        Assert.Contains("Nimic de depozitat.", await PageAsync("/warehouse/putaway"), StringComparison.Ordinal);

        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));
        var one = await PageAsync("/warehouse/putaway");
        Assert.Contains("Un produs așteaptă în zona de recepție", one, StringComparison.Ordinal);
        Assert.Contains("În recepție de la 18.11 13:50", one, StringComparison.Ordinal);
        Assert.Contains("<td class=\"num d-none d-sm-table-cell\">10 BUC</td>", one, StringComparison.Ordinal);
        Assert.Contains("<option value=\"A-01-1\"></option>", one, StringComparison.Ordinal);
        Assert.Contains("data-action=\"putaway\">Depozitează</button>", one, StringComparison.Ordinal);

        foreach (var code in new[] { "A-01-1", "A-01-2", "B-04-2" })
        {
            await browser.JsonAsync(HttpMethod.Post, $"/api/locations/{code}/block", new JsonObject { ["reason"] = "Inventar" });
        }
        await ReceiveAsync("AVZ-2", ("SKU-2", 5, 0));
        var none = await PageAsync("/warehouse/putaway");
        Assert.Contains("2 produse așteaptă", none, StringComparison.Ordinal);
        Assert.Contains("data-suggested=\"\"", none, StringComparison.Ordinal);
        Assert.Contains("Niciun raft liber", none, StringComparison.Ordinal);
        Assert.DoesNotContain("<option", none, StringComparison.Ordinal); // rafturile blocate nu se oferă

        var filtered = await PageAsync("/warehouse/putaway?q=tr%C3%ADCOURI");
        Assert.Contains("data-product=\"SKU-1\"", filtered, StringComparison.Ordinal);
        Assert.DoesNotContain("data-product=\"SKU-2\"", filtered, StringComparison.Ordinal);
        Assert.Contains("1 din 2 produse de depozitat", filtered, StringComparison.Ordinal);
        Assert.Contains("Niciun produs de depozitat pentru căutarea aleasă.", await PageAsync("/warehouse/putaway?q=nimic"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheLocationsPageShowsTheRacksByRow()
    {
        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        await warehouse.SaveLocationAsync(Location.Rack("A", 2, 1));
        await warehouse.SaveLocationAsync(Location.Rack("A", 2, 3));
        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0), ("SKU-2", 5, 0));
        await PutAsync("SKU-1", 10, "A-01-1");
        await PutAsync("SKU-2", 5, "A-01-1");
        await browser.JsonAsync(HttpMethod.Post, "/api/locations/B-04-2/block", new JsonObject { ["reason"] = "Raft deteriorat" });

        var page = await PageAsync("/warehouse/locations");
        Assert.Contains("O locație blocată", page, StringComparison.Ordinal);
        Assert.Equal(["A", "B"], Regex.Matches(page, "<h2>Rândul ([^<]+)</h2>").Select(m => m.Groups[1].Value));
        Assert.Contains("style=\"--columns: 2\"", page, StringComparison.Ordinal);
        // nivelurile coboară de la 3 la 1, păstrând golurile din fiecare coloană
        Assert.Equal(["-", "A-02-3", "A-01-2", "-", "A-01-1", "A-02-1", "B-04-2"], Regex.Matches(page, "data-code=\"([^\"]+)\"|rack-cell is-none").Select(m => m.Groups[1].Success ? m.Groups[1].Value : "-"));
        Assert.Contains("data-code=\"A-01-1\" data-blocked=\"false\"", page, StringComparison.Ordinal);
        Assert.Contains("<span class=\"rack-what\"><span class=\"mono\">SKU-1</span> · 10 BUC</span>", page, StringComparison.Ordinal);
        Assert.Contains("data-code=\"B-04-2\" data-blocked=\"true\"", page, StringComparison.Ordinal);
        Assert.Contains("<span class=\"rack-what text-danger\">Raft deteriorat</span>", page, StringComparison.Ordinal);

        // căutarea afișează doar locațiile potrivite și arată produsul căutat pe card
        var product = await PageAsync("/warehouse/locations?q=prosoape");
        Assert.Equal(["A-01-1"], Regex.Matches(product, "data-code=\"([^\"]+)\"").Select(m => m.Groups[1].Value));
        Assert.Contains("<span class=\"rack-what\">Prosoape din bumbac</span>", product, StringComparison.Ordinal);
        var blocked = await PageAsync("/warehouse/locations?q=b-04");
        Assert.Equal(["B-04-2"], Regex.Matches(blocked, "data-code=\"([^\"]+)\"").Select(m => m.Groups[1].Value));
        Assert.Contains("Nicio locație pentru", await PageAsync("/warehouse/locations?q=inexistent"), StringComparison.Ordinal);

        await database.ChangeAsync(db => db.Locations.ExecuteDeleteAsync());
        Assert.Contains("Depozitul nu are încă locații.", await PageAsync("/warehouse/locations"), StringComparison.Ordinal);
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
    private static List<string> Codes(JsonNode stock) => [.. stock["products"]!.AsArray().Select(p => p!["code"]!.GetValue<string>())];

    private static JsonNode Product(JsonNode stock, string code) => stock["products"]!.AsArray().Single(p => p!["code"]!.GetValue<string>() == code)!;

    /// <summary>Rafturile unui produs, în ordinea locațiilor: codul și cât e pe fiecare.</summary>
    private static List<(string, decimal)> Racks(JsonNode product) =>
        [.. product["racks"]!.AsArray().Select(r => (r!["code"]!.GetValue<string>(), r["quantity"]!.GetValue<decimal>()))];

    private static List<string> Moves(JsonNode page, string field) => [.. page["moves"]!.AsArray().Select(m => m![field]!.ToString())];

    private async Task PutAsync(string product, double quantity, string location)
    {
        var put = await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = product, ["quantity"] = quantity, ["location"] = location });
        Assert.True(put.Status == HttpStatusCode.OK, put.Text);
    }

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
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
