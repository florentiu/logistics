using System.Net;
using Logistics.Infrastructure.Data;
using Logistics.Web.Accounts;
using Logistics.Web.Tests.Support;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Sesiunea (cookie-ul pus la intrarea prin contul firmei) și accesul, cu cereri HTTP pe aplicația
/// pornită. Intrarea prin furnizor și conturile sunt în <see cref="SsoTest"/>, pagina de login și cine
/// vede paginile în <see cref="PagesTest"/>, cine schimbă setările în <see cref="SettingsApiTest"/>.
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
    public async Task AGuestIsSentToLoginAndTheApiAnswers401()
    {
        using var browser = app.Browser();

        Assert.Equal("/login?ReturnUrl=%2Flogout", (await browser.PostAsync("/logout")).RedirectsTo);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Status); // fără redirecționare
    }

    [Fact]
    public async Task TheSessionEndsWithTheBrowser()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");

        Assert.True(browser.IsSignedIn);
        Assert.Null(browser.SessionExpires); // cookie-ul browserului deschis, fără dată de expirare
    }

    [Fact]
    public async Task TheSessionEndsAfterTwoHoursWithoutRequests()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        // după jumătate din timp, o cerere mută expirarea cu încă două ore de acum
        app.Clock.Advance(TimeSpan.FromMinutes(70));
        Assert.Equal("dispecer@example.com dispecer", await WhoAmIAsync(browser));
        app.Clock.Advance(TimeSpan.FromMinutes(110)); // 180 de minute de la intrare, 110 de la ultima cerere
        Assert.Equal("dispecer@example.com dispecer", await WhoAmIAsync(browser));

        app.Clock.Advance(SessionCookie.IdleTimeout + TimeSpan.FromMinutes(1)); // două ore fără nicio cerere
        Assert.Equal("/login?ReturnUrl=%2Ftest%2Fwhoami", (await browser.GetAsync("/test/whoami")).RedirectsTo);
    }

    [Fact]
    public async Task TheSessionEndsAfterAShiftEvenWithRequests()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        // o cerere la fiecare oră și jumătate: expirarea de două ore se tot mută mai departe
        var worked = TimeSpan.Zero;
        while (worked + TimeSpan.FromMinutes(90) < SessionCookie.MaxAge)
        {
            app.Clock.Advance(TimeSpan.FromMinutes(90));
            worked += TimeSpan.FromMinutes(90);
            Assert.Equal("dispecer@example.com dispecer", await WhoAmIAsync(browser));
        }

        app.Clock.Advance(SessionCookie.MaxAge - worked);
        Assert.Equal("/login?ReturnUrl=%2Ftest%2Fwhoami", (await browser.GetAsync("/test/whoami")).RedirectsTo);

        // înapoi prin furnizor: o tură nouă
        await browser.LoginAsync("dispecer@example.com");
        Assert.Equal("dispecer@example.com dispecer", await WhoAmIAsync(browser));
    }

    [Fact]
    public async Task ASessionNotOpenedThroughTheProviderIsClosed()
    {
        // un cookie valid, cu amprenta contului, dar fără ora intrării prin furnizor (de pildă unul
        // de dinainte, cu „Ține-mă minte”, valabil încă două săptămâni)
        var now = app.Clock.GetUtcNow();
        await using var scope = app.Services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<LogisticsDbContext>();
        var admin = await accounts.Users.SingleAsync(user => user.Email == "admin@example.com", TestContext.Current.CancellationToken);
        var ticket = new AuthenticationTicket(UserClaims.Create(admin), new AuthenticationProperties { IsPersistent = true, IssuedUtc = now, ExpiresUtc = now.AddDays(14) }, SessionCookie.Scheme);
        var cookie = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(SessionCookie.Scheme).TicketDataFormat.Protect(ticket);
        using var browser = app.Browser();
        browser.SetCookie(SessionCookie.Name, cookie);

        Assert.Equal("/login?ReturnUrl=%2Ftest%2Fwhoami", (await browser.GetAsync("/test/whoami")).RedirectsTo);
        Assert.False(browser.IsSignedIn); // și cookie-ul se șterge
    }

    [Fact]
    public async Task AChangedSecurityStampInvalidatesTheCookie()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        Assert.True(browser.IsSignedIn);

        await using var scope = app.Services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<LogisticsDbContext>();
        await accounts.Users.Where(account => account.Email == "dispecer@example.com")
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.SecurityStamp, "stamp-schimbat"), TestContext.Current.CancellationToken);

        using var response = await browser.GetAsync("/test/whoami");
        Assert.Equal("/login?ReturnUrl=%2Ftest%2Fwhoami", response.RedirectsTo);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task AStoredRoleDifferentFromTheCookieInvalidatesTheSession()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        Assert.Equal("dispecer@example.com dispecer", await WhoAmIAsync(browser));

        await database.ChangeAsync(db => db.Users.Where(user => user.Email == "dispecer@example.com").ExecuteUpdateAsync(set => set.SetProperty(user => user.Role, "admin")));

        using var response = await browser.GetAsync("/test/whoami");
        Assert.Equal("/login?ReturnUrl=%2Ftest%2Fwhoami", response.RedirectsTo);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task ADeletedAccountIsLoggedOutAtTheNextRequest()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        await database.ChangeAsync(db => db.Users.Where(user => user.Email == "dispecer@example.com").ExecuteDeleteAsync());

        Assert.StartsWith("/login", (await browser.PostAsync("/logout")).RedirectsTo, StringComparison.Ordinal);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task RequestsWithoutTheAntiforgeryTokenGet400()
    {
        using var browser = app.Browser();
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/login/sso", withToken: false)).StatusCode);

        await browser.LoginAsync("admin@example.com");
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/logout", withToken: false)).StatusCode);
        Assert.True(browser.IsSignedIn);
    }

    [Fact]
    public async Task AfterLoginGoesBackToThePageAskedForOnlyInsideTheApp()
    {
        using var browser = app.Browser();
        Assert.Equal("/planning", (await app.IdentityProvider.SignInAsync(browser, TestPeople.Admin, "/login/sso?ReturnUrl=%2Fplanning")).RedirectsTo);

        using var other = app.Browser();
        Assert.Equal("/", (await app.IdentityProvider.SignInAsync(other, TestPeople.Admin, "/login/sso?ReturnUrl=https%3A%2F%2Fexample.com%2F")).RedirectsTo);
    }

    private static async Task<string> WhoAmIAsync(TestBrowser browser) => await (await browser.GetAsync("/test/whoami")).Content.ReadAsStringAsync();
}
