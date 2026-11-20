using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tms.Inbound;
using Tms.Shared;
using Tms.Warehouse;
using Tms.Web.Modules;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Depozitul, prin HTTP (din <c>tests/Feature/WarehouseTest.php</c>): marfa recepționată la
/// Sosiri intră în zona de recepție, se depozitează pe un raft (cel sugerat), iar mișcările
/// rămân în registru; locațiile blocate nu primesc marfă; marfa uitată în recepție apare la
/// „De rezolvat”. Fără modulul Depozit, recepția nu face stoc. Paginile vin cu paginile.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class WarehouseTest(TestDatabase database) : IAsyncLifetime
{
    // recepțiile se fac la 13:50, ca în PHP
    private readonly TmsApp app = new(start: new DateTime(2026, 11, 18, 13, 50, 0));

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
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.Equal("A-01-1", (await scope.ServiceProvider.GetRequiredService<WarehouseService>().SuggestAsync("SKU-1"))?.Code);
        }

        Assert.Equal("Scrie cantitatea ca număr.", await RefusedAsync("/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = "tot", ["location"] = "A-01-1" }));
        await RefusedAsync("/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 95, ["location"] = "A-01-1" }); // mai mult decât e
        var put = await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 94, ["location"] = " a-01-1 " });
        Assert.Equal("""{"move":{"product":"SKU-1","quantity":94,"unit":"BUC","to":"A-01-1"}}""", put.Text);

        Assert.Equal(94, await QuantityAsync("A-01-1", "SKU-1"));
        Assert.Equal(0, await QuantityAsync("RECEPTIE", "SKU-1"));
        Assert.Equal(
            """[{"kind":"receipt"},{"kind":"receipt"},{"kind":"putaway"}]""",
            (await database.RowsAsync("SELECT kind FROM stock_moves WHERE at::date = '2026-11-18' ORDER BY id")).ToJsonString());
        Assert.Equal(1, await database.ValueAsync<int>("SELECT count(*) FROM history WHERE action = 'stock.putaway' AND subject = 'SKU-1' AND user_name = 'Ana Test'"));
    }

    [Fact]
    public async Task ABlockedLocationTakesNothingUntilUnblocked()
    {
        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));

        await RefusedAsync("/api/locations/B-04-2/block", new JsonObject { ["reason"] = "" });
        Assert.Equal(
            """{"location":{"code":"B-04-2","blocked":"Raft deteriorat"}}""",
            (await browser.JsonAsync(HttpMethod.Post, "/api/locations/B-04-2/block", new JsonObject { ["reason"] = "Raft deteriorat" })).Text);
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
    public async Task WithoutTheWarehouseModuleAReceiptMakesNoStock()
    {
        var choice = new ModuleChoice(database.Database);
        await choice.SaveAsync(["inbound", "orders", "planning", "fleet", "history"]);

        await ReceiveAsync("AVZ-1", ("SKU-1", 10, 0));

        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM stock"));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 10, ["location"] = "A-01-1" })).Status);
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

    private Task<double> QuantityAsync(string location, string product) =>
        database.ValueAsync<double>("SELECT COALESCE(SUM(quantity), 0)::float8 FROM stock WHERE location = @location AND product_code = @product", new { location, product });

    private async Task<string> RefusedAsync(string path, JsonNode? body)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, path, body);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);

        return answer.Body!["error"]!.GetValue<string>();
    }

    private async Task<Dictionary<string, JsonNode?>> AttentionAsync() =>
        (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().ToDictionary(i => i!["key"]!.GetValue<string>(), i => i);

    private async Task<JsonNode?> StockHitAsync(string query) =>
        (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=" + Uri.EscapeDataString(query))).Body!["groups"]!.AsArray()
            .Single(g => g!["title"]!.GetValue<string>() == "Stoc")!["hits"]![0];

    private static string Text(JsonNode? item, string field) => item![field]!.GetValue<string>();

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture));
}
