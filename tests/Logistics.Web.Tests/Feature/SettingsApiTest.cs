using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Settings;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// API-ul Setărilor, prin HTTP: forma documentului, verificarea câmpurilor, cine vede
/// (dispecerul) și cine schimbă (administratorul), cheia API a integrării.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class SettingsApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task SettingsApi()
    {
        await database.ChangeAsync(db => db.Vehicles.Where(vehicle => vehicle.Id == "v1").ExecuteUpdateAsync(set => set.SetProperty(vehicle => vehicle.Driver, (string?)null)));
        using var browser = await LoginAsync("admin@example.com");

        var data = (await browser.JsonAsync(HttpMethod.Get, "/api/settings")).Body!.AsObject();
        Assert.Equal(["settings", "cities", "zones", "rotations", "fleet", "carrier", "canEdit"], data.Select(p => p.Key));
        Assert.True(data["canEdit"]!.GetValue<bool>());
        Assert.Equal(["name", "cui", "street", "number", "postalCode"], data["settings"]!["company"]!.AsObject().Select(p => p.Key));
        var vehicle = data["fleet"]!.AsArray().Select(v => v!.AsObject()).Single(v => v["id"]!.GetValue<string>() == "v1");
        Assert.Equal(["id", "plate", "type", "cargo", "driver"], vehicle.Select(p => p.Key));
        Assert.Equal(["l", "w", "h"], vehicle["cargo"]!.AsObject().Select(p => p.Key));
        Assert.Null(vehicle["driver"]);

        var invalid = await browser.JsonAsync(HttpMethod.Put, "/api/settings", new JsonObject { ["cutoff"] = "x" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.Status);
        Assert.True(invalid.Body!["errors"]!.AsObject().ContainsKey("cutoff"));

        // un prag golit în pagină pleacă null: refuzat pe câmp, nu salvat ca 0
        var emptied = data["settings"]!.DeepClone();
        emptied["maxRouteKm"] = null;
        emptied["carriers"]![0]!["perParcel"] = null;
        var refused = await browser.JsonAsync(HttpMethod.Put, "/api/settings", emptied);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal(SettingsValidator.Positive, refused.Body!["errors"]!["maxRouteKm"]![0]!.GetValue<string>());
        Assert.Equal(SettingsValidator.Positive, refused.Body!["errors"]!["carriers[0].perParcel"]![0]!.GetValue<string>());

        var settings = data["settings"]!.DeepClone();
        settings["company"]!["name"] = "Firma Test SRL";
        Assert.Equal("Firma Test SRL", (await browser.JsonAsync(HttpMethod.Put, "/api/settings", settings)).Body!["settings"]!["company"]!["name"]!.GetValue<string>());
        Assert.Equal("", (await browser.JsonAsync(HttpMethod.Delete, "/api/settings")).Body!["settings"]!["company"]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task DispatcherSeesButCannotChangeSettings()
    {
        using var browser = await LoginAsync("dispecer@example.com");

        var seen = await browser.JsonAsync(HttpMethod.Get, "/api/settings");
        Assert.Equal(HttpStatusCode.OK, seen.Status);
        Assert.False(seen.Body!["canEdit"]!.GetValue<bool>()); // pagina îi arată formularul oprit
        foreach (var method in new[] { HttpMethod.Put, HttpMethod.Delete })
        {
            var refused = await browser.JsonAsync(method, "/api/settings", ValidSettings());
            Assert.Equal(HttpStatusCode.Forbidden, refused.Status);
            Assert.Equal(403, refused.Body!["status"]!.GetValue<int>()); // ProblemDetails
        }
    }

    [Fact]
    public async Task AdminCanChangeSettingsAndTodaysPlanIsNoLongerConfirmed()
    {
        using var browser = await LoginAsync("admin@example.com");
        var open = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!["orders"]!.AsArray()
            .Where(o => o!["method"]!.GetValue<string>() == "neplanificat").Select(o => (JsonNode?)o!["id"]!.GetValue<string>()).ToArray();
        await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(open), ["target"] = "curier" });
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/plan/confirm")).Status);

        var settings = (await browser.JsonAsync(HttpMethod.Get, "/api/settings")).Body!["settings"]!.DeepClone();
        settings["company"]!["name"] = "Firma Test SRL";
        var saved = await browser.JsonAsync(HttpMethod.Put, "/api/settings", settings);

        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Equal("Firma Test SRL", saved.Body!["settings"]!["company"]!["name"]!.GetValue<string>());
        Assert.Null((await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!["confirmedAt"]); // regulile s-au schimbat: planul se confirmă din nou
    }

    [Fact]
    public async Task TheApiKeyIsKeptEncryptedAndNeverSentBack()
    {
        using var browser = await LoginAsync("admin@example.com");

        var withoutKey = await InnoshipSettingsAsync(browser);
        withoutKey["carriers"]![1]!.AsObject().Remove("apiKey");
        var missing = await browser.JsonAsync(HttpMethod.Put, "/api/settings", withoutKey);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missing.Status);
        Assert.Equal("""{"carriers[1].apiKey":["Pune cheia API de la Innoship."]}""", missing.Body!["errors"]!.ToJsonString());

        var saved = await browser.JsonAsync(HttpMethod.Put, "/api/settings", await InnoshipSettingsAsync(browser));
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.True(saved.Body!["carrier"]!["apiKeys"]!["curier"]!.GetValue<bool>());
        Assert.DoesNotContain("cheie-secreta", saved.Text, StringComparison.Ordinal);

        var stored = string.Join(" ", await database.QueryAsync(db => db.Settings.Select(setting => setting.Value).ToListAsync()));
        Assert.DoesNotContain("cheie-secreta", stored, StringComparison.Ordinal); // nici în setări, nici necriptată
        var planning = JsonNode.Parse(await database.QueryAsync(db => db.Settings.Where(setting => setting.Name == "planning").Select(setting => setting.Value).SingleAsync()))!;
        Assert.Equal("""{"location":"DEP-1","serviceId":1}""", planning["carriers"]![1]!["options"]!.ToJsonString());

        // fără cheie nouă, cea salvată rămâne
        var again = await InnoshipSettingsAsync(browser);
        again["carriers"]![1]!["apiKey"] = "";
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Put, "/api/settings", again)).Status);
    }

    private async Task<TestBrowser> LoginAsync(string email)
    {
        var browser = app.Browser();
        await browser.LoginAsync(email);

        return browser;
    }

    private static JsonObject ValidSettings() => new() { ["company"] = new JsonObject { ["name"] = "Firma Test SRL" } };

    // setările salvate, cu „curier” legat de Innoship
    private static async Task<JsonNode> InnoshipSettingsAsync(TestBrowser browser)
    {
        var settings = (await browser.JsonAsync(HttpMethod.Get, "/api/settings")).Body!["settings"]!.DeepClone();
        settings["company"]!["name"] = "Firma Test SRL";
        var curier = settings["carriers"]![1]!.AsObject();
        curier["integration"] = "innoship";
        curier["apiKey"] = "cheie-secreta";
        curier["options"] = new JsonObject { ["location"] = "DEP-1", ["courierId"] = null, ["serviceId"] = 1 };

        return settings;
    }
}
