using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tms.Inbound;
using Tms.Shared;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Sosirile, prin HTTP (din <c>tests/Feature/InboundTest.php</c>, ceasul la 18.11, 17:00): pașii
/// unui camion (poartă, rampă, recepție cu diferențe, plecare, lămurire), regulile rampelor,
/// istoricul, căutarea și ce apare la „De rezolvat”. Paginile (lista, rampele, recepția,
/// neconformitățile) vin cu paginile.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class InboundTest(TestDatabase database) : IAsyncLifetime
{
    private TmsApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task ATruckGoesFromGateToDepartureAndItsDifferencesGetResolved()
    {
        var id = await AnnounceAsync("AVZ-7781", "16:00", dock: 2);
        using var browser = await LoginAsync();

        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "b 214 mkd" }, ("status", "at_gate"), ("plate", "B 214 MKD"));
        Assert.Equal("Depozitul are rampele 1–4.", await RefusedAsync(browser, id, "dock", new JsonObject { ["dock"] = 9 }));
        await StepAsync(browser, id, "dock", new JsonObject { ["dock"] = 2 }, ("status", "unloading"), ("dock", 2));

        Assert.Equal("Scrie cantitățile ca numere.", await RefusedAsync(browser, id, "receive", Lines(("SKU-1", "multe", null))));
        await RefusedAsync(browser, id, "receive", Lines(("SKU-1", 96, 0))); // lipsește un produs
        await StepAsync(browser, id, "receive", Lines(("SKU-1", 90, 2), ("SKU-2", 30, 0)), ("status", "received"), ("issues", 1));

        await StepAsync(browser, id, "depart", null, ("status", "departed"));
        await RefusedAsync(browser, id, "cancel", null);

        var issue = (await AttentionAsync(browser))["inbound.issues"];
        Assert.Equal("Diferențe la recepția AVZ-7781", issue!["title"]!.GetValue<string>());
        await RefusedAsync(browser, id, "resolve", new JsonObject { ["note"] = "x" });
        await StepAsync(browser, id, "resolve", new JsonObject { ["note"] = "Furnizorul trimite diferența" });
        Assert.False((await AttentionAsync(browser)).ContainsKey("inbound.issues"));

        // fiecare pas, în istoric, pe numele dispecerului
        Assert.Equal(
            """[{"action":"arrival.checked_in","user_name":"Ana Test"},{"action":"arrival.docked","user_name":"Ana Test"},{"action":"arrival.received","user_name":"Ana Test"},{"action":"arrival.departed","user_name":"Ana Test"},{"action":"arrival.resolved","user_name":"Ana Test"}]""",
            (await database.RowsAsync("SELECT action, user_name FROM history WHERE subject = 'AVZ-7781' ORDER BY id")).ToJsonString());
        Assert.Contains("Tricouri din bumbac: lipsă 6 BUC, deteriorat 2 BUC", await database.ValueAsync<string>("SELECT details FROM history WHERE action = 'arrival.received'"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADockTakesOneTruckAtATime()
    {
        var first = await AnnounceAsync("AVZ-1", "15:00", dock: 1);
        var second = await AnnounceAsync("AVZ-2", "15:00", dock: 1);
        using var browser = await LoginAsync();
        foreach (var id in new[] { first, second })
        {
            await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "B 1 ABC" });
        }

        await StepAsync(browser, first, "dock", new JsonObject { ["dock"] = 1 });
        Assert.Equal("La rampa 1 se descarcă AVZ-1 (Textil Prod SRL). Alege altă rampă.", await RefusedAsync(browser, second, "dock", new JsonObject { ["dock"] = 1 }));
        await StepAsync(browser, second, "dock", new JsonObject { ["dock"] = 3 });

        var missing = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{second + 1}/depart"); // id-urile cresc mereu: următorul nu există încă
        Assert.Equal(HttpStatusCode.NotFound, missing.Status);
        Assert.NotNull(missing.Body!["error"]);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Post, "/api/arrivals/abc/depart")).Status);
    }

    [Fact]
    public async Task LateTrucksWaitingTrucksAndDifferencesNeedSomeone()
    {
        await app.DisposeAsync();
        app = new TmsApp(start: new DateTime(2026, 11, 18, 16, 20, 0)); // camionul de la poartă intră la 16:20 (conturile sunt deja în bază)
        await AnnounceAsync("AVZ-LATE", "16:30", dock: 1); // 30 min întârziere la 17:00
        await AnnounceAsync("AVZ-SOON", "16:50", dock: 2); // 10 min: încă în toleranță
        var waiting = await AnnounceAsync("AVZ-GATE", "16:00", dock: 3);
        using var browser = await LoginAsync();
        await StepAsync(browser, waiting, "check-in", new JsonObject { ["plate"] = "CJ 40 LGT" });
        app.Clock.Advance(TimeSpan.FromMinutes(40)); // 17:00

        var items = await AttentionAsync(browser);
        Assert.Equal(
            ("critical", "AVZ-LATE întârzie 30 min", "Textil Prod SRL, programat la 16:30 pe rampa 1.", "inbound?date=2026-11-18&status=scheduled"),
            (Text(items["inbound.late"], "severity"), Text(items["inbound.late"], "title"), Text(items["inbound.late"], "detail"), Text(items["inbound.late"], "url")));
        Assert.Equal(
            ("warning", "Un camion așteaptă la poartă de 40 min", "inbound?date=2026-11-18&status=at_gate"),
            (Text(items["inbound.gate"], "severity"), Text(items["inbound.gate"], "title"), Text(items["inbound.gate"], "url")));
        Assert.False(items.ContainsKey("inbound.issues"));
        Assert.Equal("inbound.late", items.First().Key); // cele critice întâi

        app.Clock.Advance(TimeSpan.FromMinutes(10)); // 17:10: și AVZ-SOON a trecut de toleranță
        Assert.Equal(
            ("2 camioane întârziate", "Cel mai întârziat: AVZ-LATE, 40 min."),
            (Text((await AttentionAsync(browser))["inbound.late"], "title"), Text((await AttentionAsync(browser))["inbound.late"], "detail")));
    }

    [Fact]
    public async Task SearchFindsArrivalsByNumberSupplierAndPlate()
    {
        var id = await AnnounceAsync("AVZ-7781", "16:00", dock: 2);
        using var browser = await LoginAsync();
        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "B 214 MKD" });

        JsonNode? hit = null;
        foreach (var query in new[] { "avz-7781", "textil prod", "b214mkd" })
        {
            var groups = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=" + Uri.EscapeDataString(query))).Body!["groups"]!.AsArray();
            hit = groups.Single(g => g!["title"]!.GetValue<string>() == "Sosiri")!["hits"]![0];
            Assert.Equal("AVZ-7781", hit!["title"]!.GetValue<string>());
        }
        Assert.Equal(
            ("inbound?date=2026-11-18&q=AVZ-7781", "Textil Prod SRL · B 214 MKD", "18.11, 16:00 · La poartă"),
            (Text(hit, "url"), Text(hit, "detail"), Text(hit, "hint")));
    }

    private async Task<int> AnnounceAsync(string number, string time, int dock)
    {
        var arrivals = app.Services.GetRequiredService<IArrivalRepository>();
        var saved = await arrivals.SaveAsync(Arrival.Announce(
            number, "Textil Prod SRL", "18216962", At($"2026-11-18 {time}:00"), 60, dock, null,
            [new ArrivalLine("SKU-1", "Tricouri din bumbac", "BUC", 96), new ArrivalLine("SKU-2", "Prosoape din bumbac", "BUC", 30)],
            At("2026-11-17 15:00:00")));

        return saved.Id!.Value;
    }

    private async Task<TestBrowser> LoginAsync()
    {
        var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        return browser;
    }

    // un pas reușit: 200 și sosirea cu valorile așteptate
    private static async Task StepAsync(TestBrowser browser, int id, string step, JsonNode? body, params (string Field, object Value)[] expected)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/{step}", body);
        Assert.True(answer.Status == HttpStatusCode.OK, $"{step}: {answer.Text}");
        foreach (var (field, value) in expected)
        {
            Assert.Equal(value.ToString(), answer.Body!["arrival"]![field]!.ToString());
        }
    }

    // un pas refuzat: 422 și mesajul
    private static async Task<string> RefusedAsync(TestBrowser browser, int id, string step, JsonNode? body)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/{step}", body);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);

        return answer.Body!["error"]!.GetValue<string>();
    }

    private static JsonObject Lines(params (string Code, object Received, object? Damaged)[] lines) => new()
    {
        ["lines"] = new JsonObject(lines.Select(l => KeyValuePair.Create(l.Code, (JsonNode?)new JsonObject
        {
            ["received"] = JsonValue.Create(l.Received),
            ["damaged"] = l.Damaged is null ? null : JsonValue.Create(l.Damaged),
        }))),
    };

    private static async Task<Dictionary<string, JsonNode?>> AttentionAsync(TestBrowser browser) =>
        (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray()
            .ToDictionary(i => i!["key"]!.GetValue<string>(), i => i);

    private static string Text(JsonNode? item, string field) => item![field]!.GetValue<string>();

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture));
}
