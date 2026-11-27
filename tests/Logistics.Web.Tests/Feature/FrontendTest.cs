using System.Net;
using Logistics.Web.Tests.Support;
using Microsoft.Net.Http.Headers;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// API-ul și aplicația React (<c>web/</c>), pe adrese diferite ale aceluiași site
/// (<see cref="TestApp.FrontendOrigin"/>): API-ul nu are pagini; aplicația îl citește cu cookie-ul
/// sesiunii (CORS, doar pentru adresa ei), iar o cerere care schimbă ceva cu sesiunea cuiva vine
/// doar de pe adresa ei (<c>Origin</c>).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class FrontendTest(TestDatabase database) : IAsyncLifetime
{
    private const string OtherSite = "https://alt-site.example";

    private readonly TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task TheApiHasNoPages()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        var paths = new[]
        {
            "/", "/orders", "/login", "/planning", "/containers", "/labels", "/load-plans", "/settings",
            "/warehouse/layout", "/warehouse/locations", "/warehouse/labels", "/warehouse/loading/1",
            "/app/index.html", "/build/manifest.json", "/config.json", "/favicon.ico",
        };

        foreach (var path in paths)
        {
            var page = await browser.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
            Assert.Equal("application/problem+json", page.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task OnlyTheAppReadsTheApiWithTheSession()
    {
        using var client = app.CreateClient();
        Assert.Equal(TestApp.FrontendOrigin, (await PreflightAsync(client, TestApp.FrontendOrigin)).AllowedOrigin);
        Assert.True((await PreflightAsync(client, TestApp.FrontendOrigin)).Credentials);
        Assert.Null((await PreflightAsync(client, OtherSite)).AllowedOrigin);

        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Get, "/api/me")).Status);
    }

    [Fact]
    public async Task AChangeWithTheSessionComesOnlyFromTheApp()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        foreach (var origin in new[] { OtherSite, "null" })
        {
            var refused = await browser.JsonAsync(HttpMethod.Delete, "/api/plan/moves", origin: origin);
            Assert.Equal(HttpStatusCode.Forbidden, refused.Status);
            Assert.Equal("Cererea nu vine din aplicație. Deschide aplicația și încearcă din nou.", refused.Body!["detail"]!.GetValue<string>());
        }
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Delete, "/api/plan/moves")).Status);

        // un formular de pe alt site (sau fără Origin) nu scoate pe nimeni din cont; ieșirea din aplicație, da
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/logout", fromApp: false, origin: OtherSite)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/logout", fromApp: false)).StatusCode);
        Assert.True(browser.IsSignedIn);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync("/logout")).StatusCode);
        Assert.False(browser.IsSignedIn);

        // fără sesiune, regula nu are ce apăra: butonul de intrare merge spre furnizor
        Assert.StartsWith(app.IdentityProvider.Issuer + "/authorize?", (await browser.PostAsync("/login/sso", fromApp: false)).RedirectsTo, StringComparison.Ordinal);
    }

    // ce răspunde API-ul browserului care întreabă, înainte de un POST cu JSON, dacă îl poate trimite de pe originea dată
    private static async Task<(string? AllowedOrigin, bool Credentials)> PreflightAsync(HttpClient client, string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/plan/moves");
        request.Headers.Add(HeaderNames.Origin, origin);
        request.Headers.Add(HeaderNames.AccessControlRequestMethod, "POST");
        request.Headers.Add(HeaderNames.AccessControlRequestHeaders, "content-type");
        using var response = await client.SendAsync(request);

        return (
            response.Headers.TryGetValues(HeaderNames.AccessControlAllowOrigin, out var origins) ? origins.Single() : null,
            response.Headers.TryGetValues(HeaderNames.AccessControlAllowCredentials, out var credentials) && credentials.Single() == "true");
    }
}
