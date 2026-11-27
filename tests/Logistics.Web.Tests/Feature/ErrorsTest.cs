using System.Net;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Erorile API-ului, prin HTTP: ProblemDetails (<c>application/problem+json</c>), pentru o adresă
/// necunoscută, un drept lipsă, o cerere care nu vine din aplicație sau o excepție. API-ul nu are
/// pagini (<see cref="FrontendTest"/>).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ErrorsTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task ErrorsAreProblemDetails()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        var missing = await browser.JsonAsync(HttpMethod.Get, "/api/nu-exista");
        Assert.Equal((HttpStatusCode.NotFound, 404), (missing.Status, missing.Body!["status"]!.GetValue<int>()));
        var denied = await browser.JsonAsync(HttpMethod.Delete, "/api/settings");
        Assert.Equal((HttpStatusCode.Forbidden, 403), (denied.Status, denied.Body!["status"]!.GetValue<int>()));

        // și în afara /api (ieșirea, de pe alt site): tot ProblemDetails, cu sesiunea păstrată
        var foreign = await browser.PostAsync("/logout", fromApp: false, origin: "https://alt-site.example");
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal("application/problem+json", foreign.Content.Headers.ContentType?.MediaType);
        Assert.True(browser.IsSignedIn);
    }

    [Fact]
    public async Task AnInstallationDoesNotShowTheException()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");

        var api = await browser.JsonAsync(HttpMethod.Get, "/api/test/broken");
        Assert.Equal((HttpStatusCode.InternalServerError, 500), (api.Status, api.Body!["status"]!.GetValue<int>()));
        Assert.DoesNotContain("Pagina de test s-a stricat", api.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InDevelopmentTheExceptionIsShownWhole()
    {
        await using var development = new TestApp(environment: "Development");
        using var browser = development.Browser();
        await browser.LoginAsync("admin@example.com");

        var broken = await browser.GetAsync("/test/broken");
        Assert.Equal(HttpStatusCode.InternalServerError, broken.StatusCode);
        Assert.Contains("Pagina de test s-a stricat", await broken.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
