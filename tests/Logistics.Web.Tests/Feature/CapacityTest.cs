using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Capacitatea locațiilor, prin HTTP: fișa produsului (pe pagina Produse, din API, din import și
/// înapoi în CSV), raftul sugerat cu cât încape pe el, depozitarea refuzată când nu încape, harta
/// cu ocuparea și „De rezolvat” când o locație are mai mult decât ia (după ce s-a schimbat fișa).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class CapacityTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new(start: new DateTime(2026, 11, 18, 13, 50, 0));

    private TestBrowser browser = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
        browser = app.Browser();
        await browser.LoginAsync("admin@example.com");

        // rândul A: 2 coloane de 1,8 m (2 paleți), 1.000 kg pe locație, 600 kg la nivelul 2
        var layout = new JsonObject
        {
            ["version"] = 1,
            ["building"] = new JsonObject { ["length"] = 30_000, ["width"] = 20_000, ["height"] = 8_000 },
            ["racks"] = new JsonArray(new JsonObject
            {
                ["id"] = "rack-A", ["row"] = "A", ["x"] = 3_000, ["z"] = 4_000, ["rotation"] = 0, ["depth"] = 1_000, ["height"] = 3_300, ["maxLoad"] = 1_000,
                ["bays"] = new JsonArray(new JsonObject { ["width"] = 1_800 }, new JsonObject { ["width"] = 1_800 }),
                ["levels"] = new JsonArray(new JsonObject { ["elevation"] = 150 }, new JsonObject { ["elevation"] = 1_650, ["maxLoad"] = 600 }),
            }),
            ["docks"] = new JsonArray(new JsonObject { ["id"] = "d1", ["number"] = 1, ["wall"] = "E", ["offset"] = 5_000, ["width"] = 3_500 }),
        };
        var saved = await browser.JsonAsync(HttpMethod.Put, "/api/warehouse/layout/draft", new JsonObject { ["layout"] = layout, ["revision"] = 0 });
        Assert.True(saved.Status == HttpStatusCode.OK, saved.Text);
        var published = await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 1 });
        Assert.True(published.Status == HttpStatusCode.OK, published.Text);

        await ReceiveAsync(("SKU-1", 200));
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task ASheetIsSavedImportedAndExportedAndShowsOnTheProductsPage()
    {
        Assert.Contains("href=\"/warehouse/products\"", await PageAsync("/warehouse"), StringComparison.Ordinal);
        var before = WebUtility.HtmlDecode(await PageAsync("/warehouse/products?missing=1"));
        Assert.Contains("SKU-1 · fără măsuri", Text(before), StringComparison.Ordinal);
        Assert.Contains("Doar fără măsuri (1)", before, StringComparison.Ordinal);

        var sheet = await browser.JsonAsync(HttpMethod.Put, "/api/products/SKU-1", new JsonObject { ["palletLength"] = 1_200, ["palletWidth"] = 800, ["palletHeight"] = 375, ["palletWeight"] = 400, ["perPallet"] = 40 });
        Assert.Equal(
            """{"code":"SKU-1","name":"Tricouri din bumbac","unit":"BUC","palletLength":1200,"palletWidth":800,"palletHeight":375,"palletWeight":400,"perPallet":40,"stackable":null,"rotation":null,"summary":"Palet 1.200 × 800 × 375 mm · 400 kg · 40 pe palet"}""",
            sheet.Body!["product"]!.ToJsonString(new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        var wrong = await browser.JsonAsync(HttpMethod.Put, "/api/products/SKU-1", new JsonObject { ["perPallet"] = 0 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.Status);
        Assert.Equal("Pe un palet intră între 1 și 1.000.000 de bucăți.", wrong.Body!["detail"]!.GetValue<string>());

        var imported = await browser.JsonAsync(HttpMethod.Post, "/api/products/import", new JsonObject { ["csv"] = "cod;denumire;um;greutate_palet_kg;buc_pe_palet\nNOU-1;Sosete;PER;100,5;400\n" });
        Assert.Equal("""{"added":1,"updated":0}""", imported.Text);
        var refused = await browser.JsonAsync(HttpMethod.Post, "/api/products/import", new JsonObject { ["csv"] = "cod;greutate_palet_kg\nX;abc\n;1" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal(2, refused.Body!["problems"]!.AsArray().Count);

        var page = WebUtility.HtmlDecode(await PageAsync("/warehouse/products"));
        Assert.Contains("1.200 × 800 × 375 mm", page, StringComparison.Ordinal);
        Assert.Contains("Doar fără măsuri (0)", page, StringComparison.Ordinal);
        var csv = await browser.GetAsync("/warehouse/products.csv");
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        var bytes = await csv.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]); // BOM, pentru Excel
        Assert.Equal(
            "cod;denumire;um;lungime_palet_mm;latime_palet_mm;inaltime_palet_mm;greutate_palet_kg;buc_pe_palet;stivuibil;rotatie\r\nNOU-1;Sosete;PER;;;;100,5;400;;\r\nSKU-1;Tricouri din bumbac;BUC;1200;800;375;400;40;;\r\n",
            System.Text.Encoding.UTF8.GetString(bytes[3..]));
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(h => h.Action == "product.updated" && h.Subject == "SKU-1")));
    }

    [Fact]
    public async Task PutawaySuggestsTheRackWithTheMostRoomAndRefusesWhatDoesNotFit()
    {
        await browser.JsonAsync(HttpMethod.Put, "/api/products/SKU-1", new JsonObject { ["palletLength"] = 1_200, ["palletWidth"] = 800, ["palletHeight"] = 375, ["palletWeight"] = 400, ["perPallet"] = 40 });

        // 200 nu încap nicăieri: unde încap cele mai multe (2 paleți × 40), cel mai aproape de rampă
        Assert.Equal("""{"location":"A-02-1","room":80}""", (await browser.JsonAsync(HttpMethod.Get, "/api/stock/suggest?product=SKU-1&quantity=200")).Text);
        var putaway = WebUtility.HtmlDecode(await PageAsync("/warehouse/putaway"));
        Assert.Contains("data-suggested=\"A-02-1\" data-room=\"80\"", putaway, StringComparison.Ordinal);
        Assert.Contains("· încap 80 BUC", putaway, StringComparison.Ordinal);

        Assert.Equal("Nu încape pe A-01-1: ar fi 3 paleți din 2. Mai încap 80 BUC.", await RefusedAsync("/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 90, ["location"] = "A-01-1" }));
        Assert.Equal("Nu încape pe A-01-2: ar fi 700 din 600 kg. Mai încap 60 BUC.", await RefusedAsync("/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 70, ["location"] = "A-01-2" }));
        await PutAsync("SKU-1", 80, "A-01-1");

        var map = WebUtility.HtmlDecode(await PageAsync("/warehouse/locations"));
        Assert.Contains("Plină · 100%", map, StringComparison.Ordinal);
        Assert.Equal("data-fill=\"100% ocupat · 2 paleți din 2 · 0,72 din 2,29 m³ · 800 din 1.000 kg\"", System.Text.RegularExpressions.Regex.Match(map, "data-fill=\"[^\"]+\"").Value);
        Assert.Contains("style=\"--fill: 100%\"", map, StringComparison.Ordinal);
        Assert.False((await AttentionAsync()).ContainsKey("warehouse.capacity"));

        // fișa se schimbă: 20 pe palet, deci 4 paleți pe un loc de 2
        var changed = await browser.JsonAsync(HttpMethod.Put, "/api/products/SKU-1", new JsonObject { ["perPallet"] = 20 });
        Assert.True(changed.Status == HttpStatusCode.OK, changed.Text);
        var attention = await AttentionAsync();
        var over = attention["warehouse.capacity"]!;
        Assert.Equal(("Pe A-01-1 e mai mult decât încape", "Ar fi 4 paleți din 2: mută o parte pe alt raft."), (over["title"]!.GetValue<string>(), over["detail"]!.GetValue<string>()));
        Assert.Contains("Peste capacitate · 200%", WebUtility.HtmlDecode(await PageAsync("/warehouse/locations")), StringComparison.Ordinal);
        var scene = JsonNode.Parse(WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Match(await PageAsync("/warehouse/locations?view=3d"), "data-ref=\"scene\"[^>]*>([^<]*)<").Groups[1].Value))!;
        Assert.Equal(2.0, scene["locations"]!["A-01-1"]!["fill"]!.GetValue<double>());
    }

    private static string Text(string page) => System.Text.RegularExpressions.Regex.Replace(page, "<[^>]+>", "");

    private async Task PutAsync(string product, decimal quantity, string location)
    {
        var put = await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = product, ["quantity"] = quantity, ["location"] = location });
        Assert.True(put.Status == HttpStatusCode.OK, put.Text);
    }

    private async Task<string> RefusedAsync(string path, JsonNode? body)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, path, body);
        Assert.True(answer.Status == HttpStatusCode.UnprocessableEntity, $"{path}: {answer.Status} {answer.Text}");

        return answer.Body!["detail"]!.GetValue<string>();
    }

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    private async Task<Dictionary<string, JsonNode?>> AttentionAsync() =>
        (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().ToDictionary(i => i!["key"]!.GetValue<string>(), i => i);

    // o sosire trecută prin poartă, rampă și recepție (prin API)
    private async Task ReceiveAsync(params (string Code, int Received)[] lines)
    {
        var arrival = await app.Services.GetRequiredService<IArrivalRepository>().SaveAsync(Arrival.Announce(
            "AVZ-1", "Textil Prod SRL", null, RomanianClock.At(new DateTime(2026, 11, 18, 13, 0, 0)), 60, 1, null,
            [.. lines.Select(l => new ArrivalLine(l.Code, "Tricouri din bumbac", "BUC", 1_000))],
            RomanianClock.At(new DateTime(2026, 11, 17, 15, 0, 0))));
        var id = arrival.Id!.Value;

        foreach (var (step, body) in new (string, JsonNode?)[]
        {
            ("check-in", new JsonObject { ["plate"] = "B 1 ABC" }),
            ("dock", new JsonObject { ["dock"] = 1 }),
            ("receive", new JsonObject
            {
                ["lines"] = new JsonObject(lines.Select(l => KeyValuePair.Create(l.Code, (JsonNode?)new JsonObject { ["received"] = l.Received, ["damaged"] = 0 }))),
            }),
        })
        {
            var answer = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/{step}", body);
            Assert.True(answer.Status == HttpStatusCode.OK, $"{step}: {answer.Text}");
        }
    }
}
