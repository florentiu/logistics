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
/// Inventarul, prin HTTP: pornit pe un rând, rafturile lui se blochează (nu se depozitează și nu se
/// mută marfă de pe ele); se numără raft cu raft, cu un produs găsit în plus; la închidere
/// diferențele intră în stoc ca ajustări (în registrul mișcărilor și în istoric), iar rafturile se
/// deblochează. Un inventar orb nu arată cât era; unul anulat lasă stocul cum era.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class StockCountTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new(start: new DateTime(2026, 11, 18, 13, 50, 0));

    private TestBrowser browser = null!;

    private int id; // inventarul pornit în test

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

        await ReceiveAsync(("SKU-1", 20), ("SKU-2", 30));
        await PutAsync("SKU-1", 10, "A-01-1");
        await PutAsync("SKU-2", 30, "A-01-2");
        await PutAsync("SKU-1", 10, "B-04-2");
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task ACountBlocksItsRacksAndItsDifferencesGoIntoStockWhenClosed()
    {
        var list = await browser.GetJsonAsync("/api/counts");
        Assert.Equal("""[{"row":"A","racks":2,"counting":0},{"row":"B","racks":1,"counting":0}]""", list["rows"]!.ToJsonString()); // pentru „Inventar nou”
        Assert.Empty(list["open"]!.AsArray());

        Assert.Equal("Alege rafturile de numărat.", await RefusedAsync("/api/counts", new JsonObject { ["rows"] = new JsonArray("Z") }));
        var started = await browser.JsonAsync(HttpMethod.Post, "/api/counts", new JsonObject { ["rows"] = new JsonArray(" a ") });
        Assert.Equal(2, started.Body!["count"]!["locations"]!.GetValue<int>());
        id = started.Body["count"]!["id"]!.GetValue<int>();
        var number = started.Body["count"]!["number"]!.GetValue<string>();
        Assert.Equal($"INV-{id:0000}", number);
        Assert.Equal("Rafturile alese sunt deja la inventar.", await RefusedAsync("/api/counts", new JsonObject { ["rows"] = new JsonArray("A") }));

        // cât se numără, pe rafturile rândului A nu intră și de pe ele nu pleacă marfă
        Assert.Contains(number, await RefusedAsync("/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 1, ["location"] = "A-01-1" }), StringComparison.Ordinal);
        Assert.Contains("e la inventar", await RefusedAsync("/api/stock/relocate", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 1, ["from"] = "A-01-1", ["to"] = "B-04-2" }), StringComparison.Ordinal);
        Assert.Contains("se deblochează când se închide inventarul", await RefusedAsync("/api/locations/A-01-1/unblock", null), StringComparison.Ordinal);

        var sheet = await browser.GetJsonAsync($"/api/counts/{id}");
        Assert.Equal((number, "open", false), (sheet["number"]!.GetValue<string>(), sheet["status"]!.GetValue<string>(), sheet["blind"]!.GetValue<bool>()));
        Assert.Equal(
            """{"code":"A-01-1","countedAt":null,"countedBy":null,"lines":[{"product":"SKU-1","name":"Tricouri din bumbac","unit":"BUC","expected":10,"counted":null}]}""",
            sheet["locations"]![0]!.ToJsonString(new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Assert.Equal(2, sheet["locations"]!.AsArray().Count); // 0 din 2 numărate
        var open = (await browser.GetJsonAsync("/api/counts"))["open"]!.AsArray().Single()!;
        Assert.Equal((id, 0, 2, "Ana Test"), (open["id"]!.GetValue<int>(), open["counted"]!.GetValue<int>(), open["locations"]!.GetValue<int>(), open["startedBy"]!.GetValue<string>()));

        var counted = await browser.JsonAsync(HttpMethod.Post, $"/api/counts/{id}/locations/a-01-1", new JsonObject
        {
            ["products"] = new JsonArray(new JsonObject { ["product"] = "SKU-1", ["quantity"] = 8 }),
        });
        Assert.Equal(HttpStatusCode.OK, counted.Status);
        Assert.Equal((1, 2), (counted.Body!["counted"]!.GetValue<int>(), counted.Body["total"]!.GetValue<int>()));
        Assert.Equal("Ana Test", counted.Body["location"]!["countedBy"]!.GetValue<string>());
        Assert.Equal("Mai e de numărat raftul A-01-2.", await RefusedAsync($"/api/counts/{id}/close", null));
        Assert.Equal("Scrie cantitatea ca număr (0 dacă nu e).", await RefusedAsync($"/api/counts/{id}/locations/A-01-2", new JsonObject
        {
            ["products"] = new JsonArray(new JsonObject { ["product"] = "SKU-2", ["quantity"] = null }),
        }));
        Assert.Equal($"Raftul B-04-2 nu e în inventarul {number}.", await RefusedAsync($"/api/counts/{id}/locations/B-04-2", new JsonObject { ["products"] = new JsonArray() }));

        // pe A-01-2: tot SKU-2 și, în plus, un produs care nu e nicăieri în stoc
        await CountAsync("A-01-2", new JsonObject { ["product"] = "SKU-2", ["quantity"] = 30 }, new JsonObject { ["product"] = " sku-9 ", ["quantity"] = 5, ["name"] = "Șosete", ["unit"] = "PER" });

        var differences = await browser.JsonAsync(HttpMethod.Get, $"/api/counts/{id}/differences");
        Assert.Equal(
            """[{"location":"A-01-1","product":"SKU-1","expected":10,"counted":8,"difference":-2},{"location":"A-01-2","product":"SKU-9","expected":0,"counted":5,"difference":5}]""",
            new JsonArray([.. differences.Body!["differences"]!.AsArray().Select(d => (JsonNode)new JsonObject
            {
                ["location"] = d!["location"]!.DeepClone(),
                ["product"] = d["product"]!.DeepClone(),
                ["expected"] = d["expected"]!.DeepClone(),
                ["counted"] = d["counted"]!.DeepClone(),
                ["difference"] = d["difference"]!.DeepClone(),
            })]).ToJsonString());
        Assert.Equal(("Șosete", "PER"), (differences.Body["differences"]![1]!["name"]!.GetValue<string>(), differences.Body["differences"]![1]!["unit"]!.GetValue<string>()));
        Assert.Empty(differences.Body["uncounted"]!.AsArray());

        var closed = await browser.JsonAsync(HttpMethod.Post, $"/api/counts/{id}/close", null);
        Assert.Equal(new JsonObject { ["id"] = id, ["number"] = number, ["status"] = "closed", ["differences"] = 2 }.ToJsonString(), closed.Body!["count"]!.ToJsonString());
        Assert.Equal((8m, 5m, 30m), (await QuantityAsync("A-01-1", "SKU-1"), await QuantityAsync("A-01-2", "SKU-9"), await QuantityAsync("A-01-2", "SKU-2")));
        Assert.Equal(
            """[{"code":"A-01-1","blocked":null},{"code":"A-01-2","blocked":null}]""",
            (await database.RowsAsync(db => db.Locations.Where(l => l.Code.StartsWith("A-")).OrderBy(l => l.Code).Select(l => new { l.Code, Blocked = l.BlockedReason }))).ToJsonString());
        Assert.Equal($"Inventarul {number} e închis: nu se mai schimbă.", await RefusedAsync($"/api/counts/{id}/cancel", null));

        var moves = (await browser.GetJsonAsync("/api/warehouse/moves?date=2026-11-18&kind=adjust"))["moves"]!.AsArray();
        Assert.All(moves, m => Assert.Equal("Ajustare inventar", m!["kindTitle"]!.GetValue<string>()));
        Assert.Contains("A-01-1 → lipsă la inventar", moves.Select(m => m!["route"]!.GetValue<string>()));
        Assert.Contains("găsit în plus → A-01-2", moves.Select(m => m!["route"]!.GetValue<string>()));
        Assert.Equal(
            """[{"action":"count.started"},{"action":"count.closed"}]""",
            (await database.RowsAsync(db => db.History.Where(h => h.Action.StartsWith("count.")).OrderBy(h => h.Id).Select(h => new { h.Action }))).ToJsonString());

        var after = await browser.GetJsonAsync("/api/counts");
        Assert.Empty(after["open"]!.AsArray());
        var recent = after["recent"]!.AsArray().Single()!;
        Assert.Equal((id, "closed", "Închis", 2, "Ana Test"), (recent["id"]!.GetValue<int>(), recent["status"]!.GetValue<string>(), recent["statusTitle"]!.GetValue<string>(), recent["differences"]!.GetValue<int>(), recent["closedBy"]!.GetValue<string>()));
        Assert.Equal("closed", (await browser.GetJsonAsync($"/api/counts/{id}"))["status"]!.GetValue<string>());
    }

    [Fact]
    public async Task ABlindCountHidesWhatWasThereAndACancelledOneLeavesTheStock()
    {
        // un raft blocat de mână rămâne blocat după inventar
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/locations/B-04-2/block", new JsonObject { ["reason"] = "Raft lovit" })).Status);

        var started = await browser.JsonAsync(HttpMethod.Post, "/api/counts", new JsonObject { ["all"] = true, ["blind"] = true });
        Assert.Equal(3, started.Body!["count"]!["locations"]!.GetValue<int>());
        id = started.Body["count"]!["id"]!.GetValue<int>();

        var sheet = await browser.GetJsonAsync($"/api/counts/{id}");
        Assert.True(sheet["blind"]!.GetValue<bool>()); // numărătoare oarbă
        Assert.All(sheet["locations"]!.AsArray().SelectMany(l => l!["lines"]!.AsArray()), line => Assert.Null(line!["expected"])); // cât era nu se trimite

        await CountAsync("A-01-1", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 3 });
        var cancelled = await browser.JsonAsync(HttpMethod.Post, $"/api/counts/{id}/cancel", null);
        Assert.Equal("cancelled", cancelled.Body!["count"]!["status"]!.GetValue<string>());

        Assert.Equal(10, await QuantityAsync("A-01-1", "SKU-1"));
        Assert.Equal(
            """[{"code":"A-01-1","blocked":null},{"code":"A-01-2","blocked":null},{"code":"B-04-2","blocked":"Raft lovit"}]""",
            (await database.RowsAsync(db => db.Locations.Where(l => l.Code != Location.ReceivingCode).OrderBy(l => l.Code).Select(l => new { l.Code, Blocked = l.BlockedReason }))).ToJsonString());
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(h => h.Action == "count.cancelled")));
        Assert.Equal("Anulat", (await browser.GetJsonAsync("/api/counts"))["recent"]![0]!["statusTitle"]!.GetValue<string>());
    }

    [Fact]
    public async Task TheLocationsPageLeadsToTheCounts()
    {
        Assert.Contains("href=\"/warehouse/locations/counts\"", await PageAsync("/warehouse/locations"), StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse/locations/counts\"", await PageAsync("/warehouse/locations?view=3d"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Get, "/api/counts/99")).Status);
    }

    private async Task CountAsync(string location, params JsonObject[] products)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, $"/api/counts/{id}/locations/{location}", new JsonObject { ["products"] = new JsonArray([.. products]) });
        Assert.True(answer.Status == HttpStatusCode.OK, answer.Text);
    }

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

    private async Task<string> RefusedAsync(string path, JsonNode? body)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, path, body);
        Assert.True(answer.Status == HttpStatusCode.UnprocessableEntity, $"{path}: {answer.Status} {answer.Text}");

        return answer.Body!["detail"]!.GetValue<string>();
    }

    private Task<decimal> QuantityAsync(string location, string product) =>
        database.QueryAsync(db => db.Stock.Where(s => s.Location == location && s.ProductCode == product).SumAsync(s => s.Quantity));

    // o sosire trecută prin poartă, rampă și recepție (prin API)
    private async Task ReceiveAsync(params (string Code, int Received)[] lines)
    {
        var arrival = await app.Services.GetRequiredService<IArrivalRepository>().SaveAsync(Arrival.Announce(
            "AVZ-1", "Textil Prod SRL", null, RomanianClock.At(new DateTime(2026, 11, 18, 13, 0, 0)), 60, 1, null,
            [.. lines.Select(l => new ArrivalLine(l.Code, l.Code == "SKU-1" ? "Tricouri din bumbac" : "Prosoape din bumbac", "BUC", 100))],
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
