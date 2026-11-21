using System.Net;
using Logistics.Web.Accounts;
using Logistics.Web.Tests.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Intrarea în cont și ieșirea (ASP.NET Core Identity), cu cereri HTTP pe aplicația pornită.
/// Pagina de login și cine vede paginile sunt în <see cref="PagesTest"/>, cine schimbă setările
/// în <see cref="SettingsApiTest"/>.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class AuthTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task LoginWithEmailAndPassword()
    {
        using var browser = app.Browser();
        foreach (var (email, password) in new[] { ("admin@example.com", "gresita-gresita"), ("nimeni@example.com", TestApp.Password) })
        {
            var refused = await browser.LoginAsync(email, password);
            Assert.Equal(HttpStatusCode.OK, refused.StatusCode); // pagina de login, din nou
            Assert.Contains(LoginController.Failed, await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            Assert.False(browser.IsSignedIn);
        }

        Assert.Equal("/", (await browser.LoginAsync("admin@example.com")).RedirectsTo);
        Assert.Equal("admin@example.com", browser.SignedInAs);

        Assert.Equal("/", (await browser.PostAsync("/logout")).RedirectsTo);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task AGuestIsSentToLoginAndTheApiAnswers401()
    {
        using var browser = app.Browser();

        Assert.Equal("/login?ReturnUrl=%2Flogout", (await browser.PostAsync("/logout")).RedirectsTo);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Status); // fără redirecționare
    }

    [Fact]
    public async Task MissingFieldsComeBackWithTheirMessagesAndTheEmailTyped()
    {
        using var browser = app.Browser();

        var empty = await (await browser.LoginAsync("  ", "  ", remember: true)).Content.ReadAsStringAsync();
        Assert.Contains("Scrie emailul.", empty, StringComparison.Ordinal);
        Assert.Contains("Scrie parola.", empty, StringComparison.Ordinal);
        Assert.Contains("name=\"Remember\" value=\"true\" checked=\"checked\"", empty, StringComparison.Ordinal);

        var wrong = await (await browser.LoginAsync("Ana@Example.com", "gresita-gresita")).Content.ReadAsStringAsync();
        Assert.Contains("value=\"Ana@Example.com\"", wrong, StringComparison.Ordinal);
        Assert.DoesNotContain("gresita-gresita", wrong, StringComparison.Ordinal); // parola nu se întoarce în pagină
    }

    [Fact]
    public async Task EmailIsFoundWhateverTheCaseAndSpaces()
    {
        using var browser = app.Browser();

        Assert.Equal("/", (await browser.LoginAsync("  ADMIN@Example.COM ")).RedirectsTo);
        Assert.Equal("admin@example.com", browser.SignedInAs);
    }

    [Fact]
    public async Task RememberMeKeepsTheCookieAfterTheBrowserCloses()
    {
        using var laptop = app.Browser();
        using var office = app.Browser();
        var start = app.Clock.GetUtcNow();

        await laptop.LoginAsync("admin@example.com", remember: true);
        await office.LoginAsync("admin@example.com"); // fără „Ține-mă minte”

        Assert.Equal(start + SessionCookie.RememberFor, laptop.SessionExpires);
        Assert.Null(office.SessionExpires); // cookie-ul browserului deschis

        Assert.Equal("/", (await laptop.PostAsync("/logout")).RedirectsTo);
        Assert.Equal("/", (await office.PostAsync("/logout")).RedirectsTo); // ieșirea e doar a browserului de pe care s-a ieșit
    }

    [Fact]
    public async Task TheSessionEndsAfterTwoHoursWithoutRequests()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        // după jumătate din timp, o cerere mută expirarea cu încă două ore de acum
        app.Clock.Advance(TimeSpan.FromMinutes(70));
        Assert.Equal("dispecer@example.com dispecer", await (await browser.GetAsync("/test/whoami")).Content.ReadAsStringAsync());
        app.Clock.Advance(TimeSpan.FromMinutes(110)); // 180 de minute de la intrare, 110 de la ultima cerere
        Assert.Equal("dispecer@example.com dispecer", await (await browser.GetAsync("/test/whoami")).Content.ReadAsStringAsync());

        app.Clock.Advance(SessionCookie.IdleTimeout + TimeSpan.FromMinutes(1)); // două ore fără nicio cerere
        Assert.Equal("/login?ReturnUrl=%2Ftest%2Fwhoami", (await browser.GetAsync("/test/whoami")).RedirectsTo);
    }

    [Fact]
    public async Task RememberMeEndsAfterTwoWeeksWithoutRequests()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com", remember: true);

        app.Clock.Advance(TimeSpan.FromDays(10));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/test/whoami")).StatusCode); // și mută expirarea
        app.Clock.Advance(TimeSpan.FromDays(13));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/test/whoami")).StatusCode);
        app.Clock.Advance(SessionCookie.RememberFor + TimeSpan.FromDays(1));
        Assert.StartsWith("/login", (await browser.GetAsync("/test/whoami")).RedirectsTo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChangedPasswordEndsEverySession()
    {
        using var laptop = app.Browser();
        using var phone = app.Browser();
        await laptop.LoginAsync("admin@example.com", remember: true);
        await phone.LoginAsync("admin@example.com");

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var admin = await users.FindByEmailAsync("admin@example.com");
            Assert.True((await users.ChangePasswordAsync(admin!, TestApp.Password, "alta-parola-lunga")).Succeeded);
        }

        Assert.StartsWith("/login", (await laptop.GetAsync("/test/whoami")).RedirectsTo, StringComparison.Ordinal);
        Assert.StartsWith("/login", (await phone.GetAsync("/test/whoami")).RedirectsTo, StringComparison.Ordinal);
        Assert.Equal("/", (await laptop.LoginAsync("admin@example.com", "alta-parola-lunga")).RedirectsTo);
    }

    [Fact]
    public async Task ARoleChangeIsSeenAtTheNextRequest()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        Assert.Equal("dispecer@example.com dispecer", await (await browser.GetAsync("/test/whoami")).Content.ReadAsStringAsync());

        await database.ExecuteAsync("UPDATE users SET role = 'admin' WHERE email = 'dispecer@example.com'");

        Assert.Equal("dispecer@example.com admin", await (await browser.GetAsync("/test/whoami")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ADeletedAccountIsLoggedOutAtTheNextRequest()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        await database.ExecuteAsync("DELETE FROM users WHERE email = 'dispecer@example.com'");

        Assert.StartsWith("/login", (await browser.PostAsync("/logout")).RedirectsTo, StringComparison.Ordinal);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task FiveWrongPasswordsLockTheAccountForAFewMinutes()
    {
        using var browser = app.Browser();
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await browser.LoginAsync("admin@example.com", "gresita-gresita");
        }
        Assert.True(await database.ValueAsync<bool>("SELECT lockout_end IS NOT NULL FROM users WHERE email = 'admin@example.com'"));

        var locked = await browser.LoginAsync("Admin@Example.com"); // și cu parola bună
        Assert.Contains(LoginController.Failed, await locked.Content.ReadAsStringAsync(), StringComparison.Ordinal); // același mesaj: nu spune că e un cont
        Assert.False(browser.IsSignedIn);

        Assert.Equal("/", (await browser.LoginAsync("dispecer@example.com")).RedirectsTo); // alt cont: nu e blocat
    }

    [Fact]
    public async Task TheSameEmailFromTheSameAddressGetsALimitedNumberOfAttemptsAMinute()
    {
        using var browser = app.Browser();
        for (var attempt = 1; attempt <= LoginLimiter.AttemptsPerMinute; attempt++)
        {
            var refused = await browser.LoginAsync("nimeni@example.com", "gresita-gresita");
            Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
            Assert.Contains(LoginController.Failed, await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal); // ca la un cont
        }

        var blocked = await browser.LoginAsync("Nimeni@Example.com");
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.InRange(blocked.RetryAfterSeconds ?? 0, 1, 60);

        // alt email de la aceeași adresă (alt om din același depozit) intră
        Assert.Equal("/", (await browser.LoginAsync("admin@example.com")).RedirectsTo);
    }

    [Fact]
    public async Task RequestsWithoutTheAntiforgeryTokenGet400()
    {
        using var browser = app.Browser();
        var form = new Dictionary<string, string> { ["Email"] = "admin@example.com", ["Password"] = TestApp.Password };

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/login", form, withToken: false)).StatusCode);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task AfterLoginGoesBackToThePageAskedFor()
    {
        using var browser = app.Browser();
        var refused = await (await browser.LoginAsync("admin@example.com", "gresita-gresita", path: "/login?ReturnUrl=%2Fplanning")).Content.ReadAsStringAsync();
        Assert.Contains("action=\"/login?ReturnUrl=%2Fplanning\"", refused, StringComparison.Ordinal); // tot spre pagina cerută
        Assert.Equal("/planning", (await browser.LoginAsync("admin@example.com", path: "/login?ReturnUrl=%2Fplanning")).RedirectsTo);

        using var other = app.Browser();
        Assert.Equal("/", (await other.LoginAsync("admin@example.com", path: "/login?ReturnUrl=https%3A%2F%2Fexample.com%2F")).RedirectsTo); // doar adrese din aplicație
    }

    [Fact]
    public async Task SomeoneLoggedInIsSentHomeFromLogin()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");

        Assert.Equal("/", (await browser.LoginAsync("dispecer@example.com")).RedirectsTo);
        Assert.Equal("admin@example.com", browser.SignedInAs); // nu s-a schimbat contul
    }
}
