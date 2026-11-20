using System.Net;
using System.Text.Json.Nodes;
using Tms.Web.Modules;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// API-ul foilor de colete, prin HTTP. Din <c>AppSmokeTest.php</c> (<c>testParcelsLabelsAndDeclarations</c>,
/// partea de API), <c>HistoryPageTest.php</c> (acțiunile rămân pe numele utilizatorului),
/// <c>CompanyModulesTest.php</c> (modulul oprit) și <c>AuthTest.php</c> (fără cont: 401). Foile de
/// tipărit și pagina Istoric vin cu paginile.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ParcelsApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TmsApp app = new();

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
        Assert.Equal("Verifică câmpurile marcate.", invalid.Body!["error"]!.GetValue<string>());

        var saved = (await browser.JsonAsync(HttpMethod.Put, $"/api/parcels/{order}/1", new JsonObject { ["fields"] = new JsonObject { ["notes"] = "Fragil" } })).Body!;
        Assert.Equal("Fragil", Notes(saved)["value"]!.GetValue<string>());

        var reset = (await browser.JsonAsync(HttpMethod.Delete, $"/api/parcels/{order}/1")).Body!;
        Assert.Equal(Notes(reset)["auto"]!.GetValue<string>(), Notes(reset)["value"]!.GetValue<string>()); // înapoi la datele automate

        var missing = await browser.JsonAsync(HttpMethod.Get, "/api/parcels/CMD-99999/1");
        Assert.Equal(HttpStatusCode.NotFound, missing.Status);
        Assert.Equal("""{"error":"Coletul nu există."}""", missing.Text);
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
    }

    [Fact]
    public async Task AStoppedLabelsModuleIsGone()
    {
        await new ModuleChoice(database.Database).SaveAsync(["inbound", "warehouse", "orders", "planning", "fleet", "loading", "history"]);

        var gone = await browser.JsonAsync(HttpMethod.Get, "/api/parcels");
        Assert.Equal(HttpStatusCode.NotFound, gone.Status);
        Assert.Equal("""{"error":"Pagina nu există."}""", gone.Text);
    }

    [Fact]
    public async Task WithoutAnAccountTheParcelsAre401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/parcels")).Status);
    }

    private static JsonNode Notes(JsonNode parcel) =>
        parcel["fields"]!.AsArray().Single(f => f!["key"]!.GetValue<string>() == "notes")!;
}
