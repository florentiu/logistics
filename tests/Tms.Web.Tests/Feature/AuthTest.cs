using System.Net;
using Tms.Web.Accounts;
using Tms.Web.Infrastructure;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Intrarea în cont și ieșirea, cu cereri HTTP pe aplicația pornită (din <c>tests/Feature/AuthTest.php</c>).
/// Pagina de login și cine vede paginile sunt în <see cref="PagesTest"/>, cine schimbă setările
/// în <see cref="SettingsApiTest"/>.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class AuthTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TmsApp app = new();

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
        foreach (var (email, password) in new[] { ("admin@example.com", "gresita-gresita"), ("nimeni@example.com", TmsApp.Password) })
        {
            var refused = await browser.LoginAsync(email, password);
            Assert.Equal("/login", refused.RedirectsTo);
            Assert.Equal([KeyValuePair.Create("email", LoginController.Failed)], browser.Flash().Errors);
            Assert.False(browser.IsSignedIn);
        }

        Assert.Equal("/", (await browser.LoginAsync("admin@example.com")).RedirectsTo);
        Assert.Equal("admin@example.com", browser.SignedInAs);

        Assert.Equal("/", (await browser.PostAsync("/logout")).RedirectsTo);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task GuestIsSentToLoginAndJavaScriptGetsJson401()
    {
        using var browser = app.Browser();

        Assert.Equal("/login?ReturnUrl=%2Flogout", (await browser.PostAsync("/logout")).RedirectsTo);

        var fromScript = await browser.PostAsync("/logout", fromJavaScript: true);
        Assert.Equal(HttpStatusCode.Unauthorized, fromScript.StatusCode);
        Assert.Equal("""{"error":"Sesiunea a expirat. Autentifică-te din nou."}""", await fromScript.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MissingFieldsComeBackWithLaravelMessagesAndTheEmailTyped()
    {
        using var browser = app.Browser();

        Assert.Equal("/login", (await browser.LoginAsync("  ", "  ", remember: true)).RedirectsTo);
        var flash = browser.Flash();
        Assert.Equal(
            [KeyValuePair.Create("email", "Completează câmpul email."), KeyValuePair.Create("password", "Completează câmpul parolă.")],
            flash.Errors);
        Assert.Equal([KeyValuePair.Create("email", ""), KeyValuePair.Create("remember", "on")], flash.Old);

        await browser.LoginAsync(" Ana@Example.com ", "gresita-gresita");
        Assert.Equal([KeyValuePair.Create("email", "Ana@Example.com")], browser.Flash().Old); // fără parolă
    }

    [Fact]
    public async Task EmailIsFoundWhateverTheCaseAndSpaces()
    {
        using var browser = app.Browser();

        Assert.Equal("/", (await browser.LoginAsync("  ADMIN@Example.COM ")).RedirectsTo);
        Assert.Equal("admin@example.com", browser.SignedInAs);
    }

    [Fact]
    public async Task LaravelPasswordsStillWorkAndAreRehashed()
    {
        // ce a scris PHP (password_hash, cost 12) pentru parola de test
        const string laravel = "$2y$12$uszmGhNYNQqBfnT./V91wehGCtpxMBKn6vMXpncjtj9.bmQv9qZha";
        await database.ExecuteAsync(
            "INSERT INTO users (name, email, password, role, updated_at) VALUES ('Din Laravel', 'vechi@example.com', @laravel, 'dispecer', '2026-11-01 10:00:00')",
            new { laravel });

        using var browser = app.Browser();
        Assert.Equal("/login", (await browser.LoginAsync("vechi@example.com", "alta-parola-lunga")).RedirectsTo);
        Assert.Equal(laravel, await PasswordOf("vechi@example.com")); // o parolă greșită nu schimbă nimic

        Assert.Equal("/", (await browser.LoginAsync("vechi@example.com")).RedirectsTo);
        var rehashed = await PasswordOf("vechi@example.com");
        Assert.False(UserPasswordHasher.IsBcrypt(rehashed!));
        Assert.StartsWith("AQAAAA", rehashed, StringComparison.Ordinal); // formatul Identity (v3)
        Assert.True(await database.ValueAsync<bool>("SELECT updated_at > '2026-11-01 10:00:00' FROM users WHERE email = 'vechi@example.com'"));

        await browser.PostAsync("/logout");
        Assert.Equal("/", (await browser.LoginAsync("vechi@example.com")).RedirectsTo); // și cu parola refăcută
        Assert.Equal(rehashed, await PasswordOf("vechi@example.com"));
    }

    [Fact]
    public async Task RememberMeLastsUntilALogoutOnAnyDevice()
    {
        using var laptop = app.Browser();
        using var phone = app.Browser();
        using var office = app.Browser();
        var start = app.Clock.GetUtcNow();

        await laptop.LoginAsync("admin@example.com", remember: true);
        await phone.LoginAsync("admin@example.com", remember: true);
        await office.LoginAsync("admin@example.com"); // fără „Ține-mă minte”

        Assert.InRange(laptop.SessionExpires!.Value, start + SessionCookie.RememberFor - TimeSpan.FromMinutes(1), start + SessionCookie.RememberFor + TimeSpan.FromMinutes(1));
        Assert.InRange(office.SessionExpires!.Value, start + SessionCookie.Lifetime - TimeSpan.FromMinutes(1), start + SessionCookie.Lifetime + TimeSpan.FromMinutes(1));
        var token = await database.ValueAsync<string>("SELECT remember_token FROM users WHERE email = 'admin@example.com'");
        Assert.Equal(60, token?.Length);

        Assert.Equal("/", (await laptop.PostAsync("/logout")).RedirectsTo);
        Assert.NotEqual(token, await database.ValueAsync<string>("SELECT remember_token FROM users WHERE email = 'admin@example.com'"));

        Assert.StartsWith("/login", (await phone.PostAsync("/logout")).RedirectsTo, StringComparison.Ordinal); // telefonul „ținut minte” a ieșit
        Assert.Equal("/", (await office.PostAsync("/logout")).RedirectsTo); // sesiunea obișnuită rămâne până expiră
    }

    [Fact]
    public async Task EveryRequestKeepsTheSessionForTwoMoreHours()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        // și o cerere devreme (înainte de jumătatea celor două ore) mută expirarea
        app.Clock.Advance(TimeSpan.FromMinutes(50));
        Assert.Equal("dispecer@example.com dispecer", await (await browser.GetAsync("/test/whoami")).Content.ReadAsStringAsync());
        app.Clock.Advance(TimeSpan.FromMinutes(110)); // 160 de minute de la intrare, 110 de la ultima cerere
        Assert.Equal("dispecer@example.com dispecer", await (await browser.GetAsync("/test/whoami")).Content.ReadAsStringAsync());

        app.Clock.Advance(SessionCookie.Lifetime + TimeSpan.FromMinutes(1)); // două ore fără nicio cerere
        Assert.Equal("/login?ReturnUrl=%2Ftest%2Fwhoami", (await browser.GetAsync("/test/whoami")).RedirectsTo);
    }

    [Fact]
    public async Task RememberMeIsNotExtendedAndEndsAfter400Days()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com", remember: true);

        app.Clock.Advance(TimeSpan.FromDays(399));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/test/whoami")).StatusCode);
        app.Clock.Advance(TimeSpan.FromDays(2));
        Assert.StartsWith("/login", (await browser.GetAsync("/test/whoami")).RedirectsTo, StringComparison.Ordinal);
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
    public async Task LoginIsLimitedToFiveAttemptsAMinute()
    {
        using var browser = app.Browser();
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            Assert.Equal("/login", (await browser.LoginAsync("admin@example.com", "gresita-gresita")).RedirectsTo);
        }

        var blocked = await browser.LoginAsync("Admin@Example.com"); // și cu parola bună
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.InRange(blocked.RetryAfterSeconds ?? 0, 1, 60);
        Assert.False(browser.IsSignedIn);

        Assert.Equal("/", (await browser.LoginAsync("dispecer@example.com")).RedirectsTo); // alt email: nu e oprit
    }

    [Fact]
    public async Task FormsWithoutTheCsrfTokenGet419()
    {
        using var browser = app.Browser();
        var form = new Dictionary<string, string> { ["email"] = "admin@example.com", ["password"] = TmsApp.Password };

        Assert.Equal(419, (int)(await browser.PostAsync("/login", form, withToken: false)).StatusCode);
        var fromScript = await browser.PostAsync("/login", form, withToken: false, fromJavaScript: true);
        Assert.Equal(419, (int)fromScript.StatusCode);
        Assert.Equal("""{"message":"CSRF token mismatch."}""", await fromScript.Content.ReadAsStringAsync());
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task AfterLoginGoesBackToThePageAskedFor()
    {
        using var browser = app.Browser();
        Assert.Equal("/login?ReturnUrl=%2Fplanning", (await browser.LoginAsync("admin@example.com", "gresita-gresita", path: "/login?ReturnUrl=%2Fplanning")).RedirectsTo);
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

    private Task<string?> PasswordOf(string email) => database.ValueAsync<string>("SELECT password FROM users WHERE email = @email", new { email });
}
