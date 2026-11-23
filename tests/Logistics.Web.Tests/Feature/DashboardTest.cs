using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Logistics.Domain.Planning.Dashboard;
using Logistics.Infrastructure.Planning;
using Logistics.Infrastructure.Settings;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Panoul principal prin HTTP: widgeturile se desenează din aranjarea salvată, doar
/// administratorul o schimbă (PUT /api/dashboard), iar o aranjare greșită nu se salvează.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class DashboardTest(TestDatabase database) : IAsyncLifetime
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
    public async Task WithoutASavedLayoutThePanelHasTheDefaultOneAndTheAdminCanArrangeIt()
    {
        using var browser = await LoginAsync("admin@example.com");
        var home = await TextAsync(browser, "/");

        Assert.Contains("""<div class="kpi-grid" data-ref="kpis" aria-busy="true">""", home, StringComparison.Ordinal);
        Assert.Equal(4, Regex.Count(home, "class=\"kpi kpi-skeleton placeholder-glow\" aria-hidden=\"true\""));
        foreach (var widget in new[] { "attention-list", "methods", "fleet", "zones" })
        {
            Assert.Matches($"data-ref=\"{widget}\"[^>]*aria-busy=\"true\"[^>]*>\\s*<(div|table)[^>]*dash-skeleton", home);
        }
        Assert.Equal(["attention", "methods", "fleet", "zones"], Widgets(home));
        Assert.Equal(
            "<div class=\"dash-widget grid-stack-item\" data-widget=\"zones\" data-title=\"Pe zone\" gs-id=\"zones\" gs-x=\"6\" gs-y=\"6\" gs-w=\"6\" gs-h=\"9\" gs-min-w=\"4\" gs-min-h=\"4\" style=\"grid-area: 7 / 7 / span 9 / span 6\">",
            Tag(home, "zones"));
        Assert.DoesNotContain("hidden", string.Concat(DashboardLayout.Kinds.Select(kind => Tag(home, kind.Id))), StringComparison.Ordinal);
        Assert.Contains("data-action=\"arrange\"", home, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheAdminsLayoutIsWhatEveryoneSees()
    {
        using var admin = await LoginAsync("admin@example.com");
        var layout = Layout(("zones", 0, 0, 12, 8), ("attention", 0, 8, 4, 5), ("methods", 4, 8, 8, 5));

        var saved = await admin.JsonAsync(HttpMethod.Put, "/api/dashboard", layout);
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.True(JsonNode.DeepEquals(layout, saved.Body));
        Assert.Equal("""{"widgets":[{"id":"zones","x":0,"y":0,"w":12,"h":8},{"id":"attention","x":0,"y":8,"w":4,"h":5},{"id":"methods","x":4,"y":8,"w":8,"h":5}]}""",
            await database.QueryAsync(db => db.Settings.Where(setting => setting.Name == DbDashboardLayoutStore.Row).Select(setting => setting.Value).SingleAsync()));

        using var dispatcher = await LoginAsync("dispecer@example.com");
        var home = await TextAsync(dispatcher, "/");
        Assert.Equal(["zones", "attention", "methods", "fleet"], Widgets(home)); // ordinea citirii, apoi cele ascunse
        Assert.EndsWith("style=\"grid-area: 1 / 1 / span 8 / span 12\">", Tag(home, "zones"), StringComparison.Ordinal);
        Assert.Equal( // ascunsă: fără loc pe grilă, cu mărimea pe care o primește dacă e adăugată înapoi
            "<div class=\"dash-widget\" data-widget=\"fleet\" data-title=\"Flota proprie\" gs-id=\"fleet\" gs-w=\"6\" gs-h=\"6\" gs-min-w=\"3\" gs-min-h=\"3\" hidden=\"hidden\">",
            Tag(home, "fleet"));
        Assert.DoesNotContain("data-action=\"arrange\"", home, StringComparison.Ordinal); // doar administratorul aranjează
    }

    [Fact]
    public async Task OnlyTheAdminChangesTheLayout()
    {
        using var dispatcher = await LoginAsync("dispecer@example.com");

        var refused = await dispatcher.JsonAsync(HttpMethod.Put, "/api/dashboard", Layout(("zones", 0, 0, 12, 8)));
        Assert.Equal(HttpStatusCode.Forbidden, refused.Status);
        Assert.Equal(0, await database.QueryAsync(db => db.Settings.CountAsync(setting => setting.Name == DbDashboardLayoutStore.Row)));
    }

    [Fact]
    public async Task AWrongLayoutIsNotSaved()
    {
        using var admin = await LoginAsync("admin@example.com");

        var overlapping = await admin.JsonAsync(HttpMethod.Put, "/api/dashboard", Layout(("zones", 0, 0, 8, 8), ("methods", 4, 4, 8, 8)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, overlapping.Status);
        Assert.Equal("Aranjarea nu s-a salvat: Widgeturile se suprapun.", overlapping.Body!["detail"]!.GetValue<string>());

        var outside = await admin.JsonAsync(HttpMethod.Put, "/api/dashboard", Layout(("zones", 10, 0, 6, 8)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, outside.Status);
        Assert.True(outside.Body!["errors"]!.AsObject().ContainsKey("widgets[0].w"));

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.JsonAsync(HttpMethod.Put, "/api/dashboard", new JsonObject())).Status); // fără listă: alt document
        Assert.Equal(0, await database.QueryAsync(db => db.Settings.CountAsync(setting => setting.Name == DbDashboardLayoutStore.Row)));
    }

    [Fact]
    public async Task ASavedLayoutThatIsNoLongerValidFallsBackToTheDefault()
    {
        await database.ChangeAsync(db =>
        {
            db.Settings.Add(new SettingRow { Name = DbDashboardLayoutStore.Row, Value = """{"widgets":[{"id":"zones","x":0,"y":0,"w":8,"h":8},{"id":"methods","x":4,"y":4,"w":8,"h":8}]}""" });

            return Task.CompletedTask;
        });
        using var admin = await LoginAsync("admin@example.com");

        Assert.Equal(["attention", "methods", "fleet", "zones"], Widgets(await TextAsync(admin, "/")));
    }

    private static JsonObject Layout(params (string Id, int X, int Y, int W, int H)[] widgets) => new()
    {
        ["widgets"] = new JsonArray([.. widgets.Select(w => (JsonNode?)new JsonObject { ["id"] = w.Id, ["x"] = w.X, ["y"] = w.Y, ["w"] = w.W, ["h"] = w.H })]),
    };

    private static List<string> Widgets(string html) =>
        [.. Regex.Matches(html, "data-widget=\"([a-z]+)\"").Select(match => match.Groups[1].Value)];

    // eticheta de deschidere a widgetului, pe un rând
    private static string Tag(string html, string id) =>
        Regex.Replace(Regex.Match(html, $"<div class=\"dash-widget[^\"]*\" data-widget=\"{id}\"[^>]*>").Value, @"\s+", " ");

    private async Task<TestBrowser> LoginAsync(string email)
    {
        var browser = app.Browser();
        await browser.LoginAsync(email);

        return browser;
    }

    private static async Task<string> TextAsync(TestBrowser browser, string path)
    {
        var response = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync();
    }
}
