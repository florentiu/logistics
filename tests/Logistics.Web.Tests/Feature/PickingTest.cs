using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Culegerea, prin HTTP: două comenzi fixe primesc
/// produse din ERP, listele se fac de pe rafturi (ce nu are stoc rămâne lipsă), se culege în
/// zona de expediere și se încarcă (marfa iese din depozit). La „De rezolvat”: comenzile fără
/// listă, lipsurile și listele rămase neculese. Și pagina Culegere.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class PickingTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    private TestBrowser browser = null!;

    // cele mai noi două comenzi fixe: prima are trei rânduri (unul fără cod), a doua unul
    private string first = "";
    private string second = "";

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
        await app.AddUsersAsync();

        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        foreach (var location in new[] { Location.Receiving(), Location.Dispatch(), Location.Rack("A", 1, 1), Location.Rack("A", 2, 1) })
        {
            await warehouse.SaveLocationAsync(location);
        }
        foreach (var (quantity, rack, hour) in new[] { (6m, "A-01-1", 10), (20m, "A-02-1", 11) })
        {
            var at = RomanianClock.At(new DateTime(2026, 11, 17, hour, 0, 0));
            await warehouse.RecordAsync(new StockMove(at, MoveKind.Receipt, "SKU-1", "Tricouri din bumbac", "BUC", quantity, null, Location.ReceivingCode, "AVZ-1", "Ana Test"));
            await warehouse.RecordAsync(new StockMove(at, MoveKind.Putaway, "SKU-1", "Tricouri din bumbac", "BUC", quantity, Location.ReceivingCode, rack, "AVZ-1", "Ana Test"));
        }

        var newest = await database.QueryAsync(db => db.Orders.OrderByDescending(o => o.ReceivedAt).Take(2).Select(o => o.Number).ToListAsync());
        (second, first) = (newest[0], newest[1]);
        await LinesAsync(first, """[{"sku":"SKU-1","name":"Tricouri din bumbac","qty":10},{"sku":"SKU-2","name":"Prosoape din bumbac","qty":5},{"name":"Transport","qty":1}]""");
        await LinesAsync(second, """[{"sku":"SKU-1","name":"Tricouri din bumbac","qty":4}]""");

        browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task ListsAreMadeFromTheRacksAndWhatIsMissingShows()
    {
        var before = await browser.GetJsonAsync("/api/picks");
        Assert.Equal((2, 2, 0), (before["pending"]!.GetValue<int>(), before["horizonDays"]!.GetValue<int>(), before["refill"]!.GetValue<int>())); // 2 comenzi fără listă, din ultimele 2 zile
        Assert.Empty(before["open"]!.AsArray());
        Assert.Empty(before["picked"]!.AsArray());
        Assert.Equal(("info", "2 comenzi fără listă de culegere"), await AttentionAsync("warehouse.pending"));

        Assert.Equal("""{"prepared":2}""", (await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare")).Text);
        Assert.Equal("""{"prepared":0}""", (await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare")).Text);

        var page = await browser.GetJsonAsync("/api/picks");
        Assert.Equal(0, page["pending"]!.GetValue<int>()); // toate comenzile au listă
        Assert.Equal(2, page["open"]!.AsArray().Count);
        var list = Open(page, first);
        Assert.Equal((At("2026-11-18 17:00:00"), 1, false, false, 1), (list["createdAt"]!.GetValue<DateTimeOffset>(), list["version"]!.GetValue<int>(), list["routed"]!.GetValue<bool>(), list["refillable"]!.GetValue<bool>(), list["missing"]!.GetValue<int>()));
        // rândurile, în ordinea culegerii, fiecare cu poziția lui din listă; lipsurile la urmă
        Assert.Equal(["0 SKU-1 Tricouri din bumbac A-01-1 6 BUC", "1 SKU-1 Tricouri din bumbac A-02-1 4 BUC", "2 SKU-2 Prosoape din bumbac — 5"], RouteOf(list));

        Assert.Equal(
            $$"""[{"order_number":"{{first}}","sku":"SKU-1","location":"A-01-1","quantity":6.000},{"order_number":"{{first}}","sku":"SKU-1","location":"A-02-1","quantity":4.000},{"order_number":"{{first}}","sku":"SKU-2","location":null,"quantity":5.000},{"order_number":"{{second}}","sku":"SKU-1","location":"A-02-1","quantity":4.000}]""",
            (await database.RowsAsync(db => db.Picks
                .SelectMany(p => p.Lines, (p, l) => new { p.Id, l.Position, p.OrderNumber, l.Sku, l.Location, l.Quantity })
                .OrderBy(r => r.Id).ThenBy(r => r.Position)
                .Select(r => new { r.OrderNumber, r.Sku, r.Location, r.Quantity }))).ToJsonString());

        Assert.Null(await AttentionAsync("warehouse.pending"));
        Assert.Equal(("warning", $"Comanda {first} nu are stoc destul"), await AttentionAsync("warehouse.short"));
        Assert.Null(await AttentionAsync("warehouse.picking")); // abia făcute

        app.Clock.Advance(TimeSpan.FromHours(3)); // 20:00
        // trei ore fără cereri: sesiunea s-a închis, iar dispecerul intră din nou
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.JsonAsync(HttpMethod.Get, "/api/picks")).Status);
        await browser.LoginAsync("dispecer@example.com");
        Assert.Equal(("warning", "2 comenzi neculese"), await AttentionAsync("warehouse.picking"));
    }

    [Fact]
    public async Task PickedGoodsWaitAtDispatchAndLeaveTheWarehouseWhenLoaded()
    {
        await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare");
        var id = await PickIdAsync(first);

        Assert.Equal($"Comanda {first} e „De cules”: se încarcă doar după culegere.", await RefusedAsync($"/api/picks/{id}/load", null));
        Assert.Equal("Scrie cantitățile ca numere.", await RefusedAsync($"/api/picks/{id}/pick", new JsonObject { ["picked"] = new JsonObject { ["0"] = null } }));
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick", new JsonObject { ["picked"] = new JsonObject { ["0"] = "șase" } })).Status);
        await RefusedAsync($"/api/picks/{id}/pick", new JsonObject { ["picked"] = new JsonObject { ["1"] = 9 } }); // mai mult decât e pe listă
        Assert.Equal(
            $$$"""{"pick":{"id":{{{id}}},"order":"{{{first}}}","status":"picked","incomplete":true}}""",
            (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick", new JsonObject { ["picked"] = new JsonObject { ["1"] = 3 } })).Text);

        Assert.Equal(9, await QuantityAtAsync(Location.DispatchCode));
        Assert.Equal(17, await QuantityAtAsync("A-02-1")); // din 20: 3 culese, 4 încă promise celeilalte comenzi

        var page = await browser.GetJsonAsync("/api/picks");
        var picked = page["picked"]!.AsArray().Single()!;
        Assert.Equal((id, first, At("2026-11-18 17:00:00"), "Ana Test", true), (picked["id"]!.GetValue<long>(), picked["order"]!.GetValue<string>(), picked["pickedAt"]!.GetValue<DateTimeOffset>(), picked["picker"]!.GetValue<string>(), picked["incomplete"]!.GetValue<bool>())); // cu lipsuri
        Assert.DoesNotContain(page["open"]!.AsArray(), p => p!["order"]!.GetValue<string>() == first);
        Assert.Equal(9m, (await browser.GetJsonAsync("/api/stock"))["products"]!.AsArray().Sum(p => p!["dispatch"]!.GetValue<decimal>())); // culeasă, așteaptă încărcarea

        Assert.Equal("loaded", (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/load")).Body!["pick"]!["status"]!.GetValue<string>());
        await RefusedAsync($"/api/picks/{id}/pick", null);
        Assert.Equal(0, await QuantityAtAsync(Location.DispatchCode));
        var moves = (await browser.GetJsonAsync("/api/warehouse/moves?date=2026-11-18"))["moves"]!.AsArray();
        Assert.Contains(moves, m => m!["kindTitle"]!.GetValue<string>() == "Culegere");
        Assert.Contains(moves, m => m!["kindTitle"]!.GetValue<string>() == "Încărcare" && m["route"]!.GetValue<string>() == "Expediere → Încărcată");

        Assert.Equal(
            """[{"action":"pick.done","user_name":"Ana Test"},{"action":"pick.loaded","user_name":"Ana Test"}]""",
            (await database.RowsAsync(db => db.History.Where(h => h.Subject == first).OrderBy(h => h.Id).Select(h => new { h.Action, h.UserName }))).ToJsonString());
        Assert.Equal(2, await database.QueryAsync(db => db.StockMoves.CountAsync(m => m.Kind == "dispatch" && m.ToLocation == null && m.Reference == first)));
        Assert.Equal(2, await database.QueryAsync(db => db.StockMoves.CountAsync(m => m.Kind == "pick" && m.Reference == first)));
    }

    [Fact]
    public async Task MissingGoodsAreCompletedOnceTheyArrive()
    {
        await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare"); // Prosoape: 5 lipsă
        Assert.Null(await AttentionAsync("warehouse.refill"));
        Assert.Equal(0, (await browser.GetJsonAsync("/api/picks"))["refill"]!.GetValue<int>());

        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        var at = RomanianClock.At(new DateTime(2026, 11, 18, 16, 30, 0));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Receipt, "SKU-2", "Prosoape din bumbac", "BUC", 8, null, Location.ReceivingCode, "AVZ-2", "Ana Test"));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Putaway, "SKU-2", "Prosoape din bumbac", "BUC", 8, Location.ReceivingCode, "A-02-1", "AVZ-2", "Ana Test"));

        Assert.Equal(("warning", $"Lista comenzii {first} se poate completa din stoc"), await AttentionAsync("warehouse.refill"));
        Assert.Null(await AttentionAsync("warehouse.short")); // nu mai e o lipsă fără stoc
        var page = await browser.GetJsonAsync("/api/picks");
        Assert.Equal(1, page["refill"]!.GetValue<int>());
        Assert.True(Open(page, first)["refillable"]!.GetValue<bool>());
        Assert.False(Open(page, second)["refillable"]!.GetValue<bool>()); // pe lista ei, nu pe a celeilalte

        Assert.Equal("""{"refilled":1}""", (await browser.JsonAsync(HttpMethod.Post, "/api/picks/refill")).Text);
        Assert.Null(await AttentionAsync("warehouse.refill"));
        Assert.Equal(
            """[{"sku":"SKU-2","location":"A-02-1","quantity":5.000}]""",
            (await database.RowsAsync(db => db.Picks.Where(p => p.OrderNumber == first).SelectMany(p => p.Lines).Where(l => l.Sku == "SKU-2").Select(l => new { l.Sku, l.Location, l.Quantity }))).ToJsonString());

        var id = await PickIdAsync(first);
        Assert.Equal($"Comanda {first} nu are lipsuri.", await RefusedAsync($"/api/picks/{id}/refill", null));
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(h => h.Action == "pick.refilled" && h.Subject == first && h.UserName == "Ana Test")));
    }

    [Fact]
    public async Task AListChangedSinceThePageWasOpenedIsNotPicked()
    {
        await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare"); // Prosoape: 5 lipsă
        var id = await PickIdAsync(first);
        Assert.Equal(1, Open(await browser.GetJsonAsync("/api/picks"), first)["version"]!.GetValue<int>()); // versiunea văzută de pagină

        // cât pagina e deschisă, marfa intră și altcineva completează lista: rândurile se schimbă
        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        var at = RomanianClock.At(new DateTime(2026, 11, 18, 16, 30, 0));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Receipt, "SKU-2", "Prosoape din bumbac", "BUC", 8, null, Location.ReceivingCode, "AVZ-2", "Ana Test"));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Putaway, "SKU-2", "Prosoape din bumbac", "BUC", 8, Location.ReceivingCode, "A-02-1", "AVZ-2", "Ana Test"));
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/refill")).Status);

        var stale = await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick", new JsonObject { ["picked"] = new JsonObject { ["2"] = 5 }, ["version"] = 1 });
        Assert.Equal(HttpStatusCode.Conflict, stale.Status);
        Assert.Equal(
            $"Lista de culegere a comenzii {first} s-a schimbat între timp: altcineva a lucrat pe ea. Uită-te din nou pe listă și reia pasul.",
            stale.Body!["detail"]!.GetValue<string>());
        Assert.Equal(0, await QuantityAtAsync(Location.DispatchCode)); // nimic mutat

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick", new JsonObject { ["version"] = "doi" })).Status); // nu e un număr întreg
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick", new JsonObject { ["version"] = 2 })).Status);
    }

    [Fact]
    public async Task DispatchListsTheOrdersInTheOrderTheyWerePicked()
    {
        await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare");
        var ids = await database.QueryAsync(db => db.Picks.ToDictionaryAsync(p => p.OrderNumber, p => p.Id));

        app.Clock.Advance(TimeSpan.FromMinutes(20)); // 17:20
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{ids[second]}/pick")).Status);
        app.Clock.Advance(TimeSpan.FromMinutes(20)); // 17:40
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{ids[first]}/pick")).Status);

        // întâi cea culeasă prima, deși lista ei s-a făcut a doua
        Assert.Equal([second, first], (await app.Services.GetRequiredService<IPickRepository>().WithStatusAsync(PickStatus.Picked)).Select(p => p.OrderNumber));
        var page = await browser.GetJsonAsync("/api/picks");
        Assert.Equal([second, first], page["picked"]!.AsArray().Select(p => p!["order"]!.GetValue<string>()));
        Assert.False(page["picked"]![0]!["incomplete"]!.GetValue<bool>()); // a doua comandă, întreagă
    }

    [Fact]
    public async Task TheRouteIsSimulatedIn3dAndTheShortOneCanBePutOnTheList()
    {
        await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare"); // A-01-1 (6), A-02-1 (4), Prosoape lipsă
        var id = await PickIdAsync(first);

        // în 3D: listele de cules, de ales, și cea simulată, cu rândurile în ordinea culegerii (cu poziția lor)
        var scene = Scene(await PageAsync($"/warehouse/locations?view=3d&pick={id}"));
        Assert.Equal(new[] { first, second }.Order(StringComparer.Ordinal), scene["picks"]!.AsArray().Select(p => p!["order"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        var pick = scene["pick"]!;
        Assert.Equal((first, "open", 1, false), (pick["order"]!.GetValue<string>(), pick["status"]!.GetValue<string>(), pick["version"]!.GetValue<int>(), pick["routed"]!.GetValue<bool>()));
        Assert.Equal(["0 A-01-1 6", "1 A-02-1 4", "2 — 5"], Lines(pick));
        Assert.Null(Scene(await PageAsync("/warehouse/locations?view=3d"))["pick"]);
        Assert.Null(Scene(await PageAsync("/warehouse/locations?view=3d&pick=999999"))["pick"]);

        // traseul scurt pe listă: fiecare rând o dată, peste versiunea văzută
        Assert.Equal("Ordinea trebuie să cuprindă fiecare rând al listei o singură dată (3 rânduri).", await RefusedAsync($"/api/picks/{id}/route", new JsonObject { ["order"] = new JsonArray(1, 1, 2), ["version"] = 1 }));
        Assert.Equal(HttpStatusCode.Conflict, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/route", new JsonObject { ["order"] = new JsonArray(1, 0, 2), ["version"] = 0 })).Status);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/route", new JsonObject { ["order"] = new JsonArray(1, 0, 2), ["version"] = 1, ["meters"] = 42 })).Status);

        var routed = Scene(await PageAsync($"/warehouse/locations?view=3d&pick={id}"))["pick"]!;
        Assert.Equal((2, true), (routed["version"]!.GetValue<int>(), routed["routed"]!.GetValue<bool>()));
        Assert.Equal(["0 A-02-1 4", "1 A-01-1 6", "2 — 5"], Lines(routed));
        var list = Open(await browser.GetJsonAsync("/api/picks"), first);
        Assert.True(list["routed"]!.GetValue<bool>()); // în ordinea traseului
        Assert.Equal(["0 SKU-1 Tricouri din bumbac A-02-1 4 BUC", "1 SKU-1 Tricouri din bumbac A-01-1 6 BUC", "2 SKU-2 Prosoape din bumbac — 5"], RouteOf(list));
        Assert.Contains("\"meters\":42", await database.QueryAsync(db => db.History.Where(h => h.Action == "pick.routed").Select(h => h.Details).SingleAsync()), StringComparison.Ordinal);

        // după cules, ordinea nu se mai schimbă (cantitățile au mers pe pozițiile noi)
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick", new JsonObject { ["picked"] = new JsonObject { ["0"] = 3 }, ["version"] = 2 })).Status);
        Assert.Equal(9, await QuantityAtAsync(Location.DispatchCode)); // 3 de pe A-02-1 (poziția 0), toate 6 de pe A-01-1
        Assert.Equal(
            $"Comanda {first} e „{PickStatus.Picked.Title}”: ordinea culegerii nu se mai schimbă.",
            await RefusedAsync($"/api/picks/{id}/route", new JsonObject { ["order"] = new JsonArray(0, 1, 2) }));
    }

    [Fact]
    public async Task OneOrderWithoutAListIsSaidSo()
    {
        await LinesAsync(second, "[]");

        Assert.Equal(1, (await browser.GetJsonAsync("/api/picks"))["pending"]!.GetValue<int>());
    }

    private static JsonNode Scene(string page) =>
        JsonNode.Parse(Regex.Match(page, """<script type="application/json" data-ref="scene">(.*?)</script>""", RegexOptions.Singleline).Groups[1].Value)!;

    // rândurile listei simulate: „poziția locația cantitatea”
    private static string[] Lines(JsonNode pick) =>
        [.. pick["lines"]!.AsArray().Select(l => $"{l!["index"]} {l["location"]?.GetValue<string>() ?? "—"} {l["quantity"]}")];

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture));

    private static JsonNode Open(JsonNode picks, string order) => picks["open"]!.AsArray().Single(p => p!["order"]!.GetValue<string>() == order)!;

    // rândurile unei liste de cules, în ordinea culegerii: „poziția codul numele locația cantitatea unitatea”
    private static List<string> RouteOf(JsonNode pick) =>
        [.. pick["lines"]!.AsArray().Select(l => $"{l!["index"]} {l["sku"]} {l["name"]} {l["location"]?.GetValue<string>() ?? "—"} {l["quantity"]!.GetValue<decimal>():0.###} {l["unit"]}".TrimEnd())];

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    private async Task<(string Severity, string Title)?> AttentionAsync(string key) =>
        (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().FirstOrDefault(i => i!["key"]!.GetValue<string>() == key) is { } item
            ? (item["severity"]!.GetValue<string>(), item["title"]!.GetValue<string>())
            : null;

    private async Task<string> RefusedAsync(string path, JsonNode? body)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, path, body);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);

        return answer.Body!["detail"]!.GetValue<string>();
    }

    private Task<decimal> QuantityAtAsync(string location) =>
        database.QueryAsync(db => db.Stock.Where(s => s.Location == location).SumAsync(s => s.Quantity));

    // produsele comenzii, ca din ERP (json)
    private Task LinesAsync(string number, string lines) =>
        database.ChangeAsync(db => db.Orders.Where(o => o.Number == number).ExecuteUpdateAsync(set => set.SetProperty(o => o.Lines, lines)));

    private Task<long> PickIdAsync(string number) =>
        database.QueryAsync(db => db.Picks.Where(p => p.OrderNumber == number).Select(p => p.Id).SingleAsync());
}
