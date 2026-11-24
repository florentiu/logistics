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
        var before = await PageAsync("/warehouse/picking");
        Assert.Contains("2 comenzi fără listă de culegere (din ultimele 2 zile)", before, StringComparison.Ordinal);
        Assert.Contains("data-action=\"prepare\">Fă listele de culegere</button>", before, StringComparison.Ordinal);
        Assert.Contains("Nicio listă de cules.", before, StringComparison.Ordinal);
        Assert.Contains("Nimic în zona de expediere.", before, StringComparison.Ordinal);
        Assert.Equal(("info", "2 comenzi fără listă de culegere"), await AttentionAsync("warehouse.pending"));

        Assert.Equal("""{"prepared":2}""", (await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare")).Text);
        Assert.Equal("""{"prepared":0}""", (await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare")).Text);

        var page = await PageAsync("/warehouse/picking");
        Assert.Contains("Toate comenzile din ultimele 2 zile au listă de culegere.", page, StringComparison.Ordinal);
        Assert.Contains($"data-order=\"{first}\"", page, StringComparison.Ordinal);
        Assert.Contains("lipsă stoc", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"prepare\"", page, StringComparison.Ordinal);
        Assert.Contains("<h2>De cules</h2><span class=\"caps ms-auto\">2</span>", page, StringComparison.Ordinal);
        Assert.Contains(
            "<li>\n                      <span class=\"mono pick-where\">A-01-1</span>\n                      <span>Tricouri din bumbac</span>\n                      <span class=\"pick-qty\">6 BUC</span>",
            page,
            StringComparison.Ordinal);
        Assert.Contains("<li class=\"is-missing\">\n                      <span class=\"mono pick-where\">lipsă stoc</span>\n                      <span>Prosoape din bumbac</span>", page, StringComparison.Ordinal);
        // rândurile listei, pentru fereastra „Culeasă”: JSON, cantitatea cum e în tabel (numeric cu 3 zecimale)
        Assert.Contains(
            "data-lines=\"[{&quot;index&quot;:0,&quot;sku&quot;:&quot;SKU-1&quot;,&quot;name&quot;:&quot;Tricouri din bumbac&quot;,&quot;unit&quot;:&quot;BUC&quot;,&quot;quantity&quot;:6.000,&quot;location&quot;:&quot;A-01-1&quot;},",
            page,
            StringComparison.Ordinal);
        Assert.Contains("&quot;location&quot;:null}]\"", page, StringComparison.Ordinal);
        Assert.Contains("<td class=\"mono d-none d-sm-table-cell\">18.11 17:00</td>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"refill\"", page, StringComparison.Ordinal);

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
        Assert.StartsWith("/login", (await browser.GetAsync("/warehouse/picking")).RedirectsTo, StringComparison.Ordinal);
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
            $$$"""{"pick":{"id":{{{id}}},"order":"{{{first}}}","status":"picked","short":true}}""",
            (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick", new JsonObject { ["picked"] = new JsonObject { ["1"] = 3 } })).Text);

        Assert.Equal(9, await QuantityAtAsync(Location.DispatchCode));
        Assert.Equal(17, await QuantityAtAsync("A-02-1")); // din 20: 3 culese, 4 încă promise celeilalte comenzi

        var page = await PageAsync("/warehouse/picking");
        Assert.Contains("incompletă", page, StringComparison.Ordinal);
        Assert.Contains($"<tr data-pick=\"{id}\" data-order=\"{first}\">\n              <td>\n                <span class=\"mono fw-medium\">{first}</span>", page, StringComparison.Ordinal); // la expediere, fără rândurile listei
        Assert.Contains("<td class=\"mono d-none d-sm-table-cell\">18.11 17:00</td>\n              <td class=\"d-none d-sm-table-cell\">Ana Test</td>", page, StringComparison.Ordinal);
        Assert.Contains("data-action=\"load\">Încărcată</button>", page, StringComparison.Ordinal);
        Assert.Contains("<h2>La expediere</h2><span class=\"caps ms-auto\">1</span>", page, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/warehouse/picking\" title=\"Culeasă, așteaptă încărcarea\"><span class=\"d-sm-none\">La expediere</span> 9</a>", await PageAsync("/warehouse"), StringComparison.Ordinal);

        Assert.Equal("loaded", (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/load")).Body!["pick"]!["status"]!.GetValue<string>());
        await RefusedAsync($"/api/picks/{id}/pick", null);
        Assert.Equal(0, await QuantityAtAsync(Location.DispatchCode));
        var moves = await PageAsync("/warehouse/moves?date=2026-11-18");
        Assert.Contains("Culegere", moves, StringComparison.Ordinal);
        Assert.Contains(">Încărcare</span>", WebUtility.HtmlDecode(moves), StringComparison.Ordinal);
        Assert.Contains(">Expediere → Încărcată</span>", WebUtility.HtmlDecode(moves), StringComparison.Ordinal);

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
        Assert.DoesNotContain("Completează lipsurile", await PageAsync("/warehouse/picking"), StringComparison.Ordinal);

        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        var at = RomanianClock.At(new DateTime(2026, 11, 18, 16, 30, 0));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Receipt, "SKU-2", "Prosoape din bumbac", "BUC", 8, null, Location.ReceivingCode, "AVZ-2", "Ana Test"));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Putaway, "SKU-2", "Prosoape din bumbac", "BUC", 8, Location.ReceivingCode, "A-02-1", "AVZ-2", "Ana Test"));

        Assert.Equal(("warning", $"Lista comenzii {first} se poate completa din stoc"), await AttentionAsync("warehouse.refill"));
        Assert.Null(await AttentionAsync("warehouse.short")); // nu mai e o lipsă fără stoc
        var page = await PageAsync("/warehouse/picking");
        Assert.Contains("data-action=\"refill-all\">Completează lipsurile (1)</button>", page, StringComparison.Ordinal);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(page, "data-action=\"refill\""));
        Assert.Contains($"data-order=\"{first}\"\n                data-lines=", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("data-action=\"refill\"", StringComparison.Ordinal) < page.IndexOf($"data-order=\"{second}\"", StringComparison.Ordinal)); // pe lista ei, nu pe a celeilalte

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
        Assert.Contains($"data-order=\"{first}\"\n                data-lines=", await PageAsync("/warehouse/picking"), StringComparison.Ordinal);
        Assert.Contains("data-version=\"1\"", await PageAsync("/warehouse/picking"), StringComparison.Ordinal);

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
        var page = await PageAsync("/warehouse/picking");
        Assert.True(page.IndexOf($"data-order=\"{second}\"", StringComparison.Ordinal) < page.IndexOf($"data-order=\"{first}\"", StringComparison.Ordinal));
        Assert.Contains("<span class=\"cell-muted\">—</span>", page, StringComparison.Ordinal); // a doua comandă, întreagă
    }

    [Fact]
    public async Task TheRouteIsSimulatedIn3dAndTheShortOneCanBePutOnTheList()
    {
        await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare"); // A-01-1 (6), A-02-1 (4), Prosoape lipsă
        var id = await PickIdAsync(first);
        Assert.Contains($"href=\"/warehouse/locations?view=3d&amp;pick={id}\"", await PageAsync("/warehouse/picking"), StringComparison.Ordinal);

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
        var page = await PageAsync("/warehouse/picking");
        var row = page[page.IndexOf($"data-order=\"{first}\"", StringComparison.Ordinal)..];
        row = row[..row.IndexOf("</tr>", StringComparison.Ordinal)];
        Assert.Contains("în ordinea traseului", row, StringComparison.Ordinal);
        Assert.True(row.IndexOf(">A-02-1<", StringComparison.Ordinal) < row.IndexOf(">A-01-1<", StringComparison.Ordinal));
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

        Assert.Contains("O comandă fără listă de culegere", await PageAsync("/warehouse/picking"), StringComparison.Ordinal);
    }

    private static JsonNode Scene(string page) =>
        JsonNode.Parse(Regex.Match(page, """<script type="application/json" data-ref="scene">(.*?)</script>""", RegexOptions.Singleline).Groups[1].Value)!;

    // rândurile listei simulate: „poziția locația cantitatea”
    private static string[] Lines(JsonNode pick) =>
        [.. pick["lines"]!.AsArray().Select(l => $"{l!["index"]} {l["location"]?.GetValue<string>() ?? "—"} {l["quantity"]}")];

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
