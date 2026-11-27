using System.Net;
using System.Text.Json.Nodes;
using Logistics.Infrastructure.Planning;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Aranjarea panoului principal prin HTTP (PUT /api/dashboard): o salvează doar administratorul, iar
/// o aranjare greșită nu se salvează. Regulile ei sunt în <see cref="Unit.DashboardLayoutTest"/>.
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
    public async Task TheAdminSavesTheLayout()
    {
        using var admin = await LoginAsync("admin@example.com");
        var layout = Layout(("zones", 0, 0, 12, 8), ("attention", 0, 8, 4, 5), ("methods", 4, 8, 8, 5));

        var saved = await admin.JsonAsync(HttpMethod.Put, "/api/dashboard", layout);
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.True(JsonNode.DeepEquals(layout, saved.Body));
        using var dispatcher = await LoginAsync("dispecer@example.com");
        var read = await dispatcher.JsonAsync(HttpMethod.Get, "/api/dashboard");
        Assert.Equal(HttpStatusCode.OK, read.Status);
        Assert.True(JsonNode.DeepEquals(layout, read.Body!["layout"]));
        Assert.False(read.Body["canArrange"]!.GetValue<bool>());
        Assert.Equal("""{"widgets":[{"id":"zones","x":0,"y":0,"w":12,"h":8},{"id":"attention","x":0,"y":8,"w":4,"h":5},{"id":"methods","x":4,"y":8,"w":8,"h":5}]}""",
            await database.QueryAsync(db => db.Settings.Where(setting => setting.Name == DbDashboardLayoutStore.Row).Select(setting => setting.Value).SingleAsync()));
    }

    [Fact]
    public async Task TheDashboardStartsWithTheDefaultLayout()
    {
        using var admin = await LoginAsync("admin@example.com");
        var read = await admin.JsonAsync(HttpMethod.Get, "/api/dashboard");

        Assert.Equal(HttpStatusCode.OK, read.Status);
        Assert.True(read.Body!["canArrange"]!.GetValue<bool>());
        Assert.True(JsonNode.DeepEquals(read.Body["default"], read.Body["layout"]));
        Assert.Equal(4, read.Body["kinds"]!.AsArray().Count);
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

    private static JsonObject Layout(params (string Id, int X, int Y, int W, int H)[] widgets) => new()
    {
        ["widgets"] = new JsonArray([.. widgets.Select(w => (JsonNode?)new JsonObject { ["id"] = w.Id, ["x"] = w.X, ["y"] = w.Y, ["w"] = w.W, ["h"] = w.H })]),
    };

    private async Task<TestBrowser> LoginAsync(string email)
    {
        var browser = app.Browser();
        await browser.LoginAsync(email);

        return browser;
    }
}
