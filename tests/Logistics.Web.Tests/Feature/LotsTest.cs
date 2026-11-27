using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Web.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Loturile și expirarea, prin HTTP: recepția cu loturi (refuzată când nu adună marfa bună), loturile
/// păstrate în bază la depozitare (FEFO: întâi ce expiră), pagina recepției, Stocul cu prima
/// expirare, fereastra raftului cu loturile, registrul cu lotul fiecărei mișcări și „De rezolvat”
/// cu marfa expirată și cea care expiră curând. Azi e 18.11.2026.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class LotsTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new(start: new DateTime(2026, 11, 18, 13, 50, 0));

    private TestBrowser browser = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        foreach (var location in new[] { Location.Rack("A", 1, 1), Location.Rack("A", 1, 2), Location.Receiving() })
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
    public async Task LotsAreReceivedKeptWhereTheGoodsGoAndWatchedForExpiry()
    {
        var id = await DockedAsync();
        JsonObject Receive(params (string? Number, string? Expires, decimal? Quantity)[] lots) => new()
        {
            ["lines"] = new JsonObject
            {
                ["PH-1"] = new JsonObject
                {
                    ["received"] = 96,
                    ["damaged"] = 2,
                    ["batches"] = new JsonArray([.. lots.Select(l => (JsonNode)new JsonObject { ["number"] = l.Number, ["expires"] = l.Expires, ["quantity"] = l.Quantity })]),
                },
                ["SKU-1"] = new JsonObject { ["received"] = 20, ["damaged"] = 0 },
            },
        };

        var wrong = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/receive", Receive(("L-1", "2026-12-01", 60), ("", "2026-11-10", 30)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.Status);
        Assert.Equal("Paracetamol: loturile au 90 CUT, iar marfa bună e 94 CUT.", wrong.Body!["detail"]!.GetValue<string>());
        Assert.Equal("Scrie data expirării ca dată (zz.ll.aaaa).", (await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/receive", Receive(("L-1", "1 decembrie", null)))).Body!["detail"]!.GetValue<string>());

        // 94 bune: 60 din L-1 (expiră pe 1 decembrie) și 34 fără număr, expirate deja (10 noiembrie)
        var received = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/receive", Receive(("L-1", "2026-12-01", 60), ("", "2026-11-10", 34)));
        Assert.True(received.Status == HttpStatusCode.OK, received.Text);
        var lot = (await browser.GetJsonAsync($"/api/arrivals/{id}"))["lines"]!.AsArray().Single(l => l!["code"]!.GetValue<string>() == "PH-1")!["lots"]![0]!;
        Assert.Equal(("lot L-1 · exp. 01.12.2026", 60m), (lot["title"]!.GetValue<string>(), lot["quantity"]!.GetValue<decimal>()));

        // depozitarea ia întâi ce expiră (lotul expirat), apoi din L-1
        var put = await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = "PH-1", ["quantity"] = 50, ["location"] = "A-01-1" });
        Assert.True(put.Status == HttpStatusCode.OK, put.Text);
        Assert.Equal(
            """[{"location":"A-01-1","batch":"","expires":"2026-11-10","quantity":34},{"location":"A-01-1","batch":"L-1","expires":"2026-12-01","quantity":16},{"location":"RECEPTIE","batch":"L-1","expires":"2026-12-01","quantity":44}]""",
            (await database.RowsAsync(db => db.Stock.Where(s => s.ProductCode == "PH-1").OrderBy(s => s.Location).ThenBy(s => s.Expires).Select(s => new { s.Location, s.Batch, s.Expires, Quantity = Quantities.Normalized(s.Quantity) }))).ToJsonString());

        var expiry = (await browser.GetJsonAsync("/api/stock"))["products"]!.AsArray().Single(p => p!["code"]!.GetValue<string>() == "PH-1")!["expiry"]!;
        Assert.Equal(("exp. 10.11.2026 · expirat", "danger"), (expiry["text"]!.GetValue<string>(), expiry["tone"]!.GetValue<string>()));
        Assert.Equal("2026-12-01", (await browser.GetJsonAsync("/api/stock/putaway"))["items"]!.AsArray().Single(i => i!["productCode"]!.GetValue<string>() == "PH-1")!["expires"]!.GetValue<string>());
        var map = await PageAsync("/warehouse/locations");
        Assert.Contains("Marfă expirată", WebUtility.HtmlDecode(map), StringComparison.Ordinal);
        var lots = JsonNode.Parse(WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Match(map, "data-code=\"A-01-1\"[^>]*data-stock=\"([^\"]*)\"").Groups[1].Value))![0]!["lots"]!;
        Assert.Equal(
            [("exp. 10.11.2026", "34", "expired"), ("lot L-1 · exp. 01.12.2026", "16", "soon")],
            lots.AsArray().Select(l => (l!["title"]!.GetValue<string>(), l["quantity"]!.GetValue<string>(), l["state"]!.GetValue<string>())));

        var moves = await browser.GetJsonAsync("/api/warehouse/moves?date=2026-11-18&q=L-1");
        Assert.Equal(["lot L-1 · exp. 01.12.2026", "lot L-1 · exp. 01.12.2026"], moves["moves"]!.AsArray().Select(m => m!["lot"]!.GetValue<string>()));
        Assert.Equal((2, 5), (moves["found"]!.GetValue<int>(), moves["total"]!.GetValue<int>())); // intrarea și depozitarea lotului L-1
        Assert.Equal(
            """[{"kind":"receipt","batch":"L-1","quantity":60},{"kind":"receipt","batch":"","quantity":34},{"kind":"receipt","batch":"","quantity":20},{"kind":"putaway","batch":"","quantity":34},{"kind":"putaway","batch":"L-1","quantity":16}]""",
            (await database.RowsAsync(db => db.StockMoves.OrderBy(m => m.Id).Select(m => new { m.Kind, m.Batch, Quantity = Quantities.Normalized(m.Quantity) }))).ToJsonString());

        var attention = (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().ToDictionary(i => i!["key"]!.GetValue<string>(), i => i);
        Assert.Equal("Paracetamol a expirat pe A-01-1", attention["warehouse.expired"]!["title"]!.GetValue<string>());
        Assert.Equal("2 loturi expiră în 30 de zile", attention["warehouse.expiring"]!["title"]!.GetValue<string>());
    }

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    // un aviz cu Paracetamol (100 CUT) și tricouri (20 BUC), cu camionul la rampă
    private async Task<int> DockedAsync()
    {
        var arrival = await app.Services.GetRequiredService<IArrivalRepository>().SaveAsync(Arrival.Announce(
            "AVZ-1", "Farm SRL", null, RomanianClock.At(new DateTime(2026, 11, 18, 13, 0, 0)), 60, 1, null,
            [new ArrivalLine("PH-1", "Paracetamol", "CUT", 100), new ArrivalLine("SKU-1", "Tricouri", "BUC", 20)],
            RomanianClock.At(new DateTime(2026, 11, 17, 15, 0, 0))));
        var id = arrival.Id!.Value;
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/check-in", new JsonObject { ["plate"] = "B 1 ABC" })).Status);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/dock", new JsonObject { ["dock"] = 1 })).Status);

        return id;
    }
}
