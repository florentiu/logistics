using System.Net;
using System.Text.Json.Nodes;
using Logistics.Tests.Support;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Containerele, prin HTTP, cu Traqo simulat (răspunsul din <c>tests/Support/fixtures/containers</c>):
/// administratorul alege sursele și pune cheia (care nu se mai trimite înapoi), dispecerul
/// urmărește un cod și vede drumul în listă, pe pagina containerului și în API; pașii rămân în istoric.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ContainersTest(TestDatabase database) : IAsyncLifetime
{
    private readonly FakeHttp traqo = new();

    private TestApp app = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        app = new TestApp(http: traqo);
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task OnlyTheAdminChoosesTheSourcesAndTheKeyNeverComesBack()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        var readOnly = await PageAsync(browser, "/containers/sources");
        Assert.Contains("Sursele le poate schimba doar un administrator.", readOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("type=\"password\"", readOnly, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveSourcesAsync(browser, ("traqo", 4, "cheie-traqo"))).Status);

        await browser.LoginAsync("admin@example.com");
        var saved = await SaveSourcesAsync(browser, ("traqo", 4, "cheie-traqo"));
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        JsonAssert.Equal("""[{"source": "traqo", "name": "Traqo", "position": 1, "monthlyLimit": 4, "hasKey": true, "takenThisMonth": 0}]""", saved.Body!["sources"]);
        Assert.DoesNotContain("cheie-traqo", saved.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("cheie-traqo", await PageAsync(browser, "/containers/sources"), StringComparison.Ordinal);
        var stored = await database.QueryAsync(db => db.Secrets.Where(s => s.Name == "containers.traqo.apiKey").Select(s => s.Value).SingleAsync());
        Assert.NotEqual("cheie-traqo", stored); // protejată

        var unknown = await browser.JsonAsync(HttpMethod.Put, "/api/containers/sources", new JsonObject { ["sources"] = new JsonArray(new JsonObject { ["source"] = "vizion" }) });
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "Nu există sursa „vizion”."), (unknown.Status, unknown.Body!["detail"]!.GetValue<string>()));
        Assert.Equal(
            [("container.sources", "Șef Test")],
            await database.QueryAsync(async db => (await db.History.Where(h => h.Subject == "Surse").Select(h => new { h.Action, h.UserName }).ToListAsync()).Select(h => (h.Action, h.UserName)).ToList()));
    }

    [Fact]
    public async Task ADispatcherTracksAContainerByItsCodeAndSeesItsJourney()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");
        await SaveSourcesAsync(browser, ("traqo", null, "cheie-traqo"));
        traqo.On("GET", "/container/MRSU6859427", 200, JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "tests", "Support", "fixtures", "containers", "traqo-container.json"))));
        await browser.LoginAsync("dispecer@example.com");

        var added = await browser.JsonAsync(HttpMethod.Post, "/api/containers", new JsonObject { ["number"] = "mrsu 685942-7" });
        Assert.Equal(HttpStatusCode.OK, added.Status);
        var container = added.Body!["container"]!;
        Assert.Equal(
            ("MRSU6859427", "traqo", "atSea", "Pe mare cu CONTSHIP ART, plecat din Piraeus", "2026-12-02T08:00:00+02:00", 10),
            (Text(container["number"]), Text(container["source"]), Text(container["status"]), Text(container["text"]), Text(container["eta"]), container["events"]!.AsArray().Count));
        Assert.Equal("Bearer cheie-traqo", traqo.Requests.Single().Headers["Authorization"]);

        var list = await PageAsync(browser, "/containers");
        Assert.Contains("href=\"/containers/MRSU6859427\"", list, StringComparison.Ordinal);
        Assert.Contains("Pe mare cu CONTSHIP ART, plecat din Piraeus", list, StringComparison.Ordinal);
        Assert.Contains("Mundra → Constanta", list, StringComparison.Ordinal);
        Assert.Contains("02.12 08:00", list, StringComparison.Ordinal);
        var detail = await PageAsync(browser, "/containers/MRSU6859427");
        Assert.Contains("<title>Container MRSU6859427 · Logistics</title>", detail, StringComparison.Ordinal);
        Assert.Contains("CONTSHIP ART · voiaj 647N", detail, StringComparison.Ordinal);
        Assert.Contains("GRPIR", detail, StringComparison.Ordinal);
        Assert.Contains("is-estimated", detail, StringComparison.Ordinal); // sosirea la Constanța e doar estimată
        Assert.Single((await browser.JsonAsync(HttpMethod.Get, "/api/containers")).Body!["containers"]!.AsArray());

        // același cod din nou: nu se mai întreabă; „Întreabă acum”: da
        await browser.JsonAsync(HttpMethod.Post, "/api/containers", new JsonObject { ["number"] = "MRSU6859427" });
        Assert.Single(traqo.Requests);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/containers/MRSU6859427/refresh")).Status);
        Assert.Equal(2, traqo.Requests.Count);

        var stopped = await browser.JsonAsync(HttpMethod.Delete, "/api/containers/MRSU6859427");
        Assert.False(stopped.Body!["container"]!["active"]!.GetValue<bool>());
        Assert.Contains("Urmărește din nou", await PageAsync(browser, "/containers/MRSU6859427"), StringComparison.Ordinal);
        Assert.Equal(
            """[{"action":"container.added","user_name":"Ana Test"},{"action":"container.stopped","user_name":"Ana Test"}]""",
            (await database.RowsAsync(db => db.History.Where(h => h.Subject == "MRSU6859427").OrderBy(h => h.Id).Select(h => new { h.Action, h.UserName }))).ToJsonString());
    }

    [Fact]
    public async Task TheMapShowsWhereEachContainerIsOnItsWayToConstanta()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");
        await SaveSourcesAsync(browser, ("traqo", null, "cheie-traqo"));
        traqo.On("GET", "/container/MRSU6859427", 200, JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "tests", "Support", "fixtures", "containers", "traqo-container.json"))));
        await browser.LoginAsync("dispecer@example.com");
        await browser.JsonAsync(HttpMethod.Post, "/api/containers", new JsonObject { ["number"] = "MRSU6859427" });

        Assert.Contains("<title>Harta containerelor · Logistics</title>", await PageAsync(browser, "/containers/map"), StringComparison.Ordinal);
        var features = (await browser.JsonAsync(HttpMethod.Get, "/api/containers/map")).Body!["features"]!.AsArray();
        var kinds = features.Select(f => Text(f!["properties"]!["kind"])).ToList();
        Assert.Equal(["traveled", "remaining", "container", "port", "port", "port"], kinds);

        // plecat din Piraeus pe 17.11 la 11:00, așteptat la Constanța pe 02.12: acum (18.11, 17:00) e în Marea Egee
        // (drumul iese întâi spre sud, din golful Saronic, apoi urcă spre Dardanele)
        var container = features[2]!;
        Assert.Equal(("MRSU6859427", "Pe mare", "CONTSHIP ART", true), (Text(container["properties"]!["number"]), Text(container["properties"]!["statusTitle"]), Text(container["properties"]!["vessel"]), container["properties"]!["atSea"]!.GetValue<bool>()));
        var (lng, lat) = Coordinates(container["geometry"]!["coordinates"]!);
        Assert.InRange(lat, 36.5, 40.5);
        Assert.InRange(lng, 23, 27);
        var traveled = features[0]!["geometry"]!["coordinates"]!.AsArray();
        var remaining = features[1]!["geometry"]!["coordinates"]!.AsArray();
        Assert.Equal(((69.727, 22.839), (lng, lat)), (Coordinates(traveled[0]!), Coordinates(traveled[^1]!))); // din Mundra până acum
        Assert.Equal(((lng, lat), (28.65, 44.17)), (Coordinates(remaining[0]!), Coordinates(remaining[^1]!))); // de acum până la Constanța
        Assert.Equal(
            [("INMUN", false), ("GRPIR", false), ("ROCND", true)],
            features.Skip(3).Select(f => (Text(f!["properties"]!["code"]), f!["properties"]!["destination"]!.GetValue<bool>())));

        await browser.JsonAsync(HttpMethod.Delete, "/api/containers/MRSU6859427");
        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/containers/map")).Body!["features"]!.AsArray()); // cel oprit nu mai e pe hartă
    }

    [Fact]
    public async Task AWrongCodeOrAnUntrackedContainerIsRefusedAndWithoutSourcesTheContainerSaysWhy()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        var wrong = await browser.JsonAsync(HttpMethod.Post, "/api/containers", new JsonObject { ["number"] = "MRSU6859428" });
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "MRSU6859428: cifra de control nu se potrivește. Verifică codul."), (wrong.Status, wrong.Body!["detail"]!.GetValue<string>()));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Get, "/api/containers/CSQU3054383")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/containers/CSQU3054383")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/containers/abc")).StatusCode);

        var waiting = (await browser.JsonAsync(HttpMethod.Post, "/api/containers", new JsonObject { ["number"] = "CSQU3054383" })).Body!["container"]!;
        Assert.Equal(("noAccess", "Nicio sursă aleasă: Containere → Surse."), (Text(waiting["lastResult"]), Text(waiting["problem"])));
        Assert.Contains("Nicio sursă aleasă: Containere → Surse.", await PageAsync(browser, "/containers"), StringComparison.Ordinal);
        Assert.Empty(traqo.Requests);
    }

    private static Task<JsonAnswer> SaveSourcesAsync(TestBrowser browser, params (string Source, int? Limit, string Key)[] sources) =>
        browser.JsonAsync(HttpMethod.Put, "/api/containers/sources", new JsonObject
        {
            ["sources"] = new JsonArray([.. sources.Select(s => (JsonNode)new JsonObject { ["source"] = s.Source, ["monthlyLimit"] = s.Limit })]),
            ["keys"] = new JsonObject(sources.Select(s => KeyValuePair.Create(s.Source, (JsonNode?)s.Key))),
        });

    private static async Task<string> PageAsync(TestBrowser browser, string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    private static string? Text(JsonNode? node) => node?.GetValue<string>();

    private static (double Lng, double Lat) Coordinates(JsonNode point) => (point[0]!.GetValue<double>(), point[1]!.GetValue<double>());
}
