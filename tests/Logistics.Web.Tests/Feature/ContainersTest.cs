using System.Net;
using System.Text.Json.Nodes;
using Logistics.Tests.Support;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Containerele, prin HTTP, cu Traqo simulat (răspunsul din <c>tests/Support/fixtures/containers</c>):
/// administratorul alege sursele și pune cheia (care nu se mai trimite înapoi), dispecerul
/// urmărește un cod și vede drumul în listă, în fișa containerului și pe hartă; pașii rămân în istoric.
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
        Assert.False((await browser.JsonAsync(HttpMethod.Get, "/api/containers/sources")).Body!["canEdit"]!.GetValue<bool>()); // pagina îi arată sursele oprite
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveSourcesAsync(browser, ("traqo", 4, "cheie-traqo"))).Status);

        await browser.LoginAsync("admin@example.com");
        var saved = await SaveSourcesAsync(browser, ("traqo", 4, "cheie-traqo"));
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.True(saved.Body!["canEdit"]!.GetValue<bool>());
        JsonAssert.Equal("""[{"source": "traqo", "name": "Traqo", "position": 1, "monthlyLimit": 4, "hasKey": true, "takenThisMonth": 0}]""", saved.Body!["sources"]);
        Assert.DoesNotContain("cheie-traqo", saved.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("cheie-traqo", (await browser.JsonAsync(HttpMethod.Get, "/api/containers/sources")).Text, StringComparison.Ordinal);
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
            ("MRSU6859427", "Traqo", "Pe mare", "accent", "Pe mare cu CONTSHIP ART, plecat din Piraeus", "2026-12-02T08:00:00+02:00"),
            (Text(container["number"]), Text(container["sourceName"]), Text(container["statusTitle"]), Text(container["tone"]), Text(container["text"]), Text(container["eta"])));
        // drumul pe porturi: fiecare port cu evenimentele lui, toate cele 10 de la sursă
        var stops = added.Body!["stops"]!.AsArray();
        Assert.Equal(["Mundra", "Piraeus", "Constanta"], stops.Select(stop => Text(stop!["port"]!["name"])));
        Assert.Equal(10, stops.Sum(stop => stop!["events"]!.AsArray().Count));
        Assert.Equal("Bearer cheie-traqo", traqo.Requests.Single().Headers["Authorization"]);

        var list = (await browser.JsonAsync(HttpMethod.Get, "/api/containers")).Body!;
        Assert.Equal((1, 1, 1, 50), (list["containers"]!.AsArray().Count, list["active"]!.GetValue<int>(), list["page"]!.GetValue<int>(), list["perPage"]!.GetValue<int>()));
        Assert.Equal("MRSU6859427", Text((await browser.JsonAsync(HttpMethod.Get, "/api/containers/MRSU6859427")).Body!["container"]!["number"]));

        // același cod din nou: nu se mai întreabă; „Întreabă acum”: da
        await browser.JsonAsync(HttpMethod.Post, "/api/containers", new JsonObject { ["number"] = "MRSU6859427" });
        Assert.Single(traqo.Requests);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/containers/MRSU6859427/refresh")).Status);
        Assert.Equal(2, traqo.Requests.Count);

        var stopped = await browser.JsonAsync(HttpMethod.Delete, "/api/containers/MRSU6859427");
        Assert.False(stopped.Body!["container"]!["active"]!.GetValue<bool>());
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

        var map = (await browser.JsonAsync(HttpMethod.Get, "/api/containers/map")).Body!;
        Assert.Equal(["traveled", "remaining"], map["routes"]!.AsArray().Select(route => Text(route!["kind"])));

        // plecat din Piraeus pe 17.11 la 11:00, așteptat la Constanța pe 02.12: acum (18.11, 17:00) e în Marea Egee
        // (drumul iese întâi spre sud, din golful Saronic, apoi urcă spre Dardanele)
        var container = map["containers"]!.AsArray().Single()!;
        Assert.Equal(("MRSU6859427", "Pe mare", "CONTSHIP ART", true), (Text(container["number"]), Text(container["statusTitle"]), Text(container["vessel"]), container["atSea"]!.GetValue<bool>()));
        var (lat, lng) = Point(container["position"]!);
        Assert.InRange(lat, 36.5, 40.5);
        Assert.InRange(lng, 23, 27);
        var traveled = map["routes"]![0]!["line"]!.AsArray();
        var remaining = map["routes"]![1]!["line"]!.AsArray();
        Assert.Equal(((22.839, 69.727), (lat, lng)), (Point(traveled[0]!), Point(traveled[^1]!))); // din Mundra până acum
        Assert.Equal(((lat, lng), (44.17, 28.65)), (Point(remaining[0]!), Point(remaining[^1]!))); // de acum până la Constanța
        Assert.Equal(
            [("INMUN", false), ("GRPIR", false), ("ROCND", true)],
            map["ports"]!.AsArray().Select(port => (Text(port!["code"]), port!["destination"]!.GetValue<bool>())));

        await browser.JsonAsync(HttpMethod.Delete, "/api/containers/MRSU6859427");
        var stopped = (await browser.JsonAsync(HttpMethod.Get, "/api/containers/map")).Body!;
        Assert.Equal((0, 0, 0), (stopped["routes"]!.AsArray().Count, stopped["containers"]!.AsArray().Count, stopped["ports"]!.AsArray().Count)); // cel oprit nu mai e pe hartă
    }

    [Fact]
    public async Task AWrongCodeOrAnUntrackedContainerIsRefusedAndWithoutSourcesTheContainerSaysWhy()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        var wrong = await browser.JsonAsync(HttpMethod.Post, "/api/containers", new JsonObject { ["number"] = "MRSU6859428" });
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "MRSU6859428: cifra de control nu se potrivește. Verifică codul."), (wrong.Status, wrong.Body!["detail"]!.GetValue<string>()));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Get, "/api/containers/CSQU3054383")).Status);

        var waiting = (await browser.JsonAsync(HttpMethod.Post, "/api/containers", new JsonObject { ["number"] = "CSQU3054383" })).Body!["container"]!;
        Assert.Equal(("danger", "Nicio sursă aleasă: Containere → Surse."), (Text(waiting["problemTone"]), Text(waiting["problem"])));
        Assert.Empty(traqo.Requests);
    }

    private static Task<JsonAnswer> SaveSourcesAsync(TestBrowser browser, params (string Source, int? Limit, string Key)[] sources) =>
        browser.JsonAsync(HttpMethod.Put, "/api/containers/sources", new JsonObject
        {
            ["sources"] = new JsonArray([.. sources.Select(s => (JsonNode)new JsonObject { ["source"] = s.Source, ["monthlyLimit"] = s.Limit })]),
            ["keys"] = new JsonObject(sources.Select(s => KeyValuePair.Create(s.Source, (JsonNode?)s.Key))),
        });

    private static string? Text(JsonNode? node) => node?.GetValue<string>();

    private static (double Lat, double Lng) Point(JsonNode point) => (point["lat"]!.GetValue<double>(), point["lng"]!.GetValue<double>());
}
