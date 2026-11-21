using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Logistics.Settings;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// API-ul Setărilor și logo-ul firmei, prin HTTP: forma documentului, verificarea câmpurilor,
/// cine vede (dispecerul) și cine schimbă (administratorul), cheia API a integrării, logo-ul.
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
        using var browser = await LoginAsync("admin@example.com");

        var data = (await browser.JsonAsync(HttpMethod.Get, "/api/settings")).Body!.AsObject();
        Assert.Equal(["settings", "cities", "zones", "fleet", "carrier"], data.Select(p => p.Key));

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

        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Get, "/api/settings")).Status);
        foreach (var (method, path) in new[] { (HttpMethod.Put, "/api/settings"), (HttpMethod.Delete, "/api/settings"), (HttpMethod.Delete, "/api/settings/logo") })
        {
            var refused = await browser.JsonAsync(method, path, ValidSettings());
            Assert.Equal(HttpStatusCode.Forbidden, refused.Status);
            Assert.Equal(403, refused.Body!["status"]!.GetValue<int>()); // ProblemDetails
        }
        using var logo = new MultipartFormDataContent { { new ByteArrayContent([0x89, 0x50, 0x4E, 0x47]), "logo", "logo.png" } };
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.SendAsync(HttpMethod.Post, "/api/settings/logo", logo)).Status);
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

        var stored = string.Join(" ", (await database.RowsAsync("SELECT value FROM settings")).Select(r => r!["value"]!.GetValue<string>()));
        Assert.DoesNotContain("cheie-secreta", stored, StringComparison.Ordinal); // nici în setări, nici necriptată
        var planning = JsonNode.Parse((await database.ValueAsync<string>("SELECT value FROM settings WHERE name = 'planning'"))!)!;
        Assert.Equal("""{"location":"DEP-1","serviceId":1}""", planning["carriers"]![1]!["options"]!.ToJsonString());

        // fără cheie nouă, cea salvată rămâne
        var again = await InnoshipSettingsAsync(browser);
        again["carriers"]![1]!["apiKey"] = "";
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Put, "/api/settings", again)).Status);
    }

    [Fact]
    public async Task TheLogoIsCheckedStoredAndServed()
    {
        using var browser = await LoginAsync("admin@example.com");

        var uploaded = await UploadAsync(browser, Png(120, 40), "logo.png");
        Assert.Equal(HttpStatusCode.OK, uploaded.Status);
        var company = uploaded.Body!["settings"]!["company"]!;
        Assert.Equal("logo-firma.png", company["logoFile"]!.GetValue<string>());
        Assert.True(company["logoVersion"]!.GetValue<long>() > 0);

        var served = await browser.GetAsync("/company-logo?v=" + company["logoVersion"]);
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal("image/png", served.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", served.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(Png(120, 40), await served.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Delete, "/api/settings/logo")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/company-logo")).StatusCode);
        Assert.Empty(Directory.EnumerateFiles(app.Storage, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task AWrongLogoIsRefusedWithTheReason()
    {
        using var browser = await LoginAsync("admin@example.com");

        Assert.Equal("Logo-ul trebuie să fie PNG, JPG sau WebP.", await ErrorAsync(browser, "GIF89a fals"u8.ToArray(), "logo.png"));
        Assert.Equal("Imaginea e prea mare (cel mult 4000 × 4000 px).", await ErrorAsync(browser, Png(4001, 10), "logo.png"));
        Assert.Equal("Imaginea e prea mare (cel mult 2 MB).", await ErrorAsync(browser, [.. Png(10, 10), .. new byte[2 * 1024 * 1024]], "logo.png"));
        Assert.Equal("Alege o imagine.", await ErrorAsync(browser, [], "logo.png"));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/company-logo")).StatusCode);
    }

    [Fact]
    public async Task TheLogoIsServedWithoutAnAccountForTheLoginPage()
    {
        using var guest = app.Browser();
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync("/company-logo")).StatusCode); // fără logo: 404, nu login

        using var admin = await LoginAsync("admin@example.com");
        var version = (await UploadAsync(admin, Png(120, 40), "logo.png")).Body!["settings"]!["company"]!["logoVersion"];

        Assert.Contains($"<img src=\"/company-logo?v={version}\"", await (await guest.GetAsync("/login")).Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var served = await guest.GetAsync("/company-logo?v=" + version);
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal("image/png", served.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png(120, 40), await served.Content.ReadAsByteArrayAsync());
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

    private static Task<JsonAnswer> UploadAsync(TestBrowser browser, byte[] image, string name)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(image);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "logo", name);

        return browser.SendAsync(HttpMethod.Post, "/api/settings/logo", form);
    }

    private static async Task<string> ErrorAsync(TestBrowser browser, byte[] image, string name)
    {
        var answer = await UploadAsync(browser, image, name);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);

        return answer.Body!["detail"]!.GetValue<string>();
    }

    // un PNG minim: semnătura și antetul IHDR cu lățimea și înălțimea
    private static byte[] Png(int width, int height)
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 0, 0, 0, 0, 0, 0, 8, 6, 0, 0, 0];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), height);

        return png;
    }
}
