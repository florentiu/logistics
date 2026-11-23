using System.Net;
using System.Text.Json.Nodes;
using Logistics.Host.Tests.Support;
using Logistics.Platform.Modules;

namespace Logistics.Host.Tests.Feature;

/// <summary>
/// API-ul foilor de colete, prin HTTP: corecturile (rămân pe numele utilizatorului și se văd în
/// pagina Istoric), modulul oprit și cererile fără cont (401). Foile de tipărit sunt în
/// <see cref="LabelsPagesTest"/>.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ParcelsApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    private TestBrowser browser = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
        await app.AddUsersAsync();
        browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task ParcelsApi()
    {
        var groups = (await browser.JsonAsync(HttpMethod.Get, "/api/parcels")).Body!["groups"]!.AsArray();
        Assert.NotEmpty(groups);
        var order = groups[0]!["orders"]![0]!["id"]!.GetValue<string>();

        var parcel = (await browser.JsonAsync(HttpMethod.Get, $"/api/parcels/{order}/1")).Body!.AsObject();
        Assert.Equal(["code", "n", "total", "fields"], parcel.Select(p => p.Key));

        var invalid = await browser.JsonAsync(HttpMethod.Put, $"/api/parcels/{order}/1", new JsonObject { ["fields"] = new JsonObject { ["date"] = "ieri" } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.Status);
        Assert.Equal("Verifică câmpurile marcate.", invalid.Body!["detail"]!.GetValue<string>());

        var saved = (await browser.JsonAsync(HttpMethod.Put, $"/api/parcels/{order}/1", new JsonObject { ["fields"] = new JsonObject { ["notes"] = "Fragil" } })).Body!;
        Assert.Equal("Fragil", Notes(saved)["value"]!.GetValue<string>());

        var reset = (await browser.JsonAsync(HttpMethod.Delete, $"/api/parcels/{order}/1")).Body!;
        Assert.Equal(Notes(reset)["auto"]!.GetValue<string>(), Notes(reset)["value"]!.GetValue<string>()); // înapoi la datele automate

        var missing = await browser.JsonAsync(HttpMethod.Get, "/api/parcels/CMD-99999/1");
        Assert.Equal(HttpStatusCode.NotFound, missing.Status);
        Assert.Equal("Coletul nu există.", missing.Body!["detail"]!.GetValue<string>());
    }

    [Fact]
    public async Task ActionsAreKeptOnTheUserWhoDidThem()
    {
        var order = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!["orders"]![0]!["id"]!.GetValue<string>();
        await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(order), ["target"] = "vehicle:v2" });
        await browser.JsonAsync(HttpMethod.Put, $"/api/parcels/{order}/1", new JsonObject { ["fields"] = new JsonObject { ["notes"] = "Fragil" } });

        var user = await database.ValueAsync<long>("SELECT id FROM users WHERE email = 'dispecer@example.com'");
        Assert.Equal(
            $$$"""[{"at":"2026-11-18 17:00:00","user_id":{{{user}}},"user_name":"Ana Test","action":"plan.move","subject":"{{{order}}}"},{"at":"2026-11-18 17:00:00","user_id":{{{user}}},"user_name":"Ana Test","action":"label.corrected","subject":"{{{order}}}-01"}]""",
            (await database.RowsAsync("SELECT at, user_id, user_name, action, subject FROM history ORDER BY id")).ToJsonString());

        await database.ExecuteAsync(
            """
            INSERT INTO history (at, user_name, action, subject, details) VALUES
              ('2026-11-18 17:01+02', 'Sistem', 'action.removed', 'VECHE-1', '{}'),
              ('2026-11-18 17:02+02', 'Sistem', 'plan.move', 'VECHE-2', 'null')
            """);

        // Cele mai noi întâi, pe ziua de azi. Intrările din formate vechi nu intră în numărătoare.
        var page = await PageAsync("/history");
        Assert.Matches(
            $"Foaie corectată</span>.*>{order}-01</span>.*Observații: — → Fragil</span>.*Mutare</span>.*>{order}</span>.*Propunerea automată → Mașina B 02 LOG</span>",
            page.ReplaceLineEndings(" "));
        Assert.Contains(">Ana Test</td>", page, StringComparison.Ordinal);
        Assert.Contains(">17:00:00</time>", page, StringComparison.Ordinal);
        Assert.Contains("2 acțiuni", page, StringComparison.Ordinal);
        Assert.DoesNotContain("VECHE-", page, StringComparison.Ordinal);
        Assert.Contains("<title>Istoric · Logistics</title>", page, StringComparison.Ordinal);

        var parcel = await PageAsync($"/history?q=+{order}-01+");
        Assert.Contains("Foaie corectată</span>", parcel, StringComparison.Ordinal);
        Assert.DoesNotContain("Mutare</span>", parcel, StringComparison.Ordinal);
        Assert.Contains("1 acțiune", parcel, StringComparison.Ordinal);
        Assert.Contains($"name=\"q\" value=\"{order}-01\"", parcel, StringComparison.Ordinal);

        var moves = await PageAsync($"/history?date=2026-11-18&q={order}&action=plan.move");
        Assert.Contains("Mutare</span>", moves, StringComparison.Ordinal);
        Assert.DoesNotContain("Foaie corectată</span>", moves, StringComparison.Ordinal);
        Assert.Contains("1 acțiune", moves, StringComparison.Ordinal);
        Assert.Contains("href=\"/history?date=2026-11-18\"", moves, StringComparison.Ordinal);
        var unmatched = await PageAsync($"/history?q={order}-01&action=plan.move&page=20");
        Assert.Contains("Nicio acțiune pentru filtrele alese.", unmatched, StringComparison.Ordinal);
        Assert.Contains("0 acțiuni", unmatched, StringComparison.Ordinal);

        var yesterday = await PageAsync("/history?date=2026-11-17");
        Assert.Contains("Nicio acțiune în ziua aleasă.", yesterday, StringComparison.Ordinal);
        Assert.Contains("value=\"2026-11-17\"", yesterday, StringComparison.Ordinal);
        Assert.Contains("value=\"2026-11-18\"", await PageAsync("/history?date=2026-02-30"), StringComparison.Ordinal); // o zi care nu există: azi
    }

    [Fact]
    public async Task AStoppedLabelsModuleIsGone()
    {
        await new ModuleChoice(database.Database).SaveAsync(["inbound", "warehouse", "orders", "planning", "fleet", "loading", "history"]);

        var gone = await browser.JsonAsync(HttpMethod.Get, "/api/parcels");
        Assert.Equal(HttpStatusCode.NotFound, gone.Status);
        Assert.Equal(404, gone.Body!["status"]!.GetValue<int>()); // ProblemDetails
    }

    [Fact]
    public async Task WithoutAnAccountTheParcelsAre401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/parcels")).Status);
    }

    [Fact]
    public async Task WithoutTheHistoryModuleThereIsNoHistoryPage()
    {
        await new ModuleChoice(database.Database).SaveAsync(["inbound", "warehouse", "orders", "planning", "fleet", "labels", "shipping", "loading"]);

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/history")).StatusCode);
    }

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    private static JsonNode Notes(JsonNode parcel) =>
        parcel["fields"]!.AsArray().Single(f => f!["key"]!.GetValue<string>() == "notes")!;
}
