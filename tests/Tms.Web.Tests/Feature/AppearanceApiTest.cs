using System.Net;
using System.Text.Json.Nodes;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// API-ul paginii Aspect: dispecerul îl vede, administratorul îl schimbă (din
/// <c>tests/Feature/AppearanceApiTest.php</c>). Că tema salvată ajunge în fiecare pagină
/// (<c>data-scheme</c>, <c>--tms-*</c>) se verifică odată cu paginile.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class AppearanceApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TmsApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task DispatcherSeesButCannotChange()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        var data = await browser.JsonAsync(HttpMethod.Get, "/api/appearance");
        Assert.Equal(HttpStatusCode.OK, data.Status);
        Assert.Equal("standard", data.Body!["appearance"]!["theme"]!.GetValue<string>());
        Assert.Equal(4, data.Body["themes"]!.AsArray().Count);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/appearance/preview", new JsonObject { ["theme"] = "contrast" })).Status);

        foreach (var method in new[] { HttpMethod.Put, HttpMethod.Delete })
        {
            var refused = await browser.JsonAsync(method, "/api/appearance", new JsonObject { ["theme"] = "contrast" });
            Assert.Equal(HttpStatusCode.Forbidden, refused.Status);
            Assert.Equal("""{"error":"Doar un administrator poate face asta."}""", refused.Text); // din AuthTest.php
        }
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM settings WHERE name = 'appearance'"));
    }

    [Fact]
    public async Task AdminSavesAndResets()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");

        var invalid = await browser.JsonAsync(HttpMethod.Put, "/api/appearance", new JsonObject { ["theme"] = "neon" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.Status);
        Assert.Equal("""{"error":"Verifică valorile marcate.","errors":{"theme":"Alege una dintre variante."}}""", invalid.Text);

        var saved = await browser.JsonAsync(HttpMethod.Put, "/api/appearance", new JsonObject
        {
            ["theme"] = "carbune", ["accent"] = "#e0a548", ["radius"] = "discrete", ["font"] = "plex", ["shell"] = "deschisa",
        });
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Equal("#e0a548", saved.Body!["tokens"]!["accent"]!.GetValue<string>());
        Assert.Equal("2px", saved.Body["tokens"]!["radius"]!.GetValue<string>());
        Assert.Equal("#262626", saved.Body["tokens"]!["shell-bg"]!.GetValue<string>()); // bara de sus, din tema închisă
        Assert.Equal("deschisa", saved.Body["appearance"]!["shell"]!.GetValue<string>());
        Assert.Contains("""
            "shells":{"deschisa":"Deschisă","inchisa":"Închisă"}
            """, saved.Text, StringComparison.Ordinal); // diacriticele scrise ca atare, ca în Laravel
        Assert.Equal(
            """{"theme":"carbune","accent":"#e0a548","radius":"discrete","font":"plex","shell":"deschisa"}""",
            await database.ValueAsync<string>("SELECT value FROM settings WHERE name = 'appearance'"));

        var reset = await browser.JsonAsync(HttpMethod.Delete, "/api/appearance");
        Assert.Equal("standard", reset.Body!["appearance"]!["theme"]!.GetValue<string>());
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM settings WHERE name = 'appearance'"));
    }

    [Fact]
    public async Task PreviewShowsTokensWithoutSaving()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        var preview = await browser.JsonAsync(HttpMethod.Post, "/api/appearance/preview", new JsonObject { ["theme"] = "seara", ["accent"] = "#E0A548" });
        Assert.Equal(("dark", "#e0a548"), (preview.Body!["scheme"]!.GetValue<string>(), preview.Body["tokens"]!["accent"]!.GetValue<string>()));
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM settings"));

        var wrong = await browser.JsonAsync(HttpMethod.Post, "/api/appearance/preview", new JsonObject { ["accent"] = "roșu" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.Status);
        Assert.Equal("Culoarea trebuie să fie de forma #1d1d1b.", wrong.Body!["errors"]!["accent"]!.GetValue<string>());
    }

    [Fact]
    public async Task TheSavedThemeIsTheStyleOfEveryPage()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");
        await browser.JsonAsync(HttpMethod.Put, "/api/appearance", new JsonObject { ["theme"] = "carbune", ["accent"] = "#e0a548", ["radius"] = "discrete" });

        var appearance = await app.AppearanceAsync();
        Assert.Equal("dark", await appearance.SchemeAsync());
        var style = await appearance.StyleAsync();
        Assert.StartsWith("""<style id="tms-theme">html:root{--tms-scheme:dark;--tms-bg:#161616;""", style, StringComparison.Ordinal);
        Assert.Contains("--tms-accent:#e0a548;", style, StringComparison.Ordinal);
        Assert.Contains("--tms-radius:2px;", style, StringComparison.Ordinal);
        Assert.EndsWith("--tms-shell-accent:#e0a548;}</style>", style, StringComparison.Ordinal);
    }
}
