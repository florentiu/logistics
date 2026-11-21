using System.Net;
using System.Text.Json.Nodes;
using Logistics.Web.Accounts;
using Logistics.Web.Infrastructure;
using Logistics.Web.Tests.Support;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Intrarea prin contul firmei (OpenID Connect), pe tot drumul HTTP: butonul din pagina de
/// login, furnizorul de identitate (simulat, <see cref="FakeIdentityProvider"/>), întoarcerea
/// în aplicație și contul din aplicație. Furnizorul hotărăște cine intră și cu ce rol.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class SsoTest(TestDatabase database) : IAsyncLifetime
{
    private static readonly Person Admin = new("ana-sub", "ana.pop@example.com", "Ana Pop", [User.Admin]);

    private static readonly Person Dispatcher = new("ion-sub", "ion.ionescu@example.com", "Ion Ionescu", [User.Dispatcher]);

    private readonly FakeIdentityProvider provider = new();

    private TestApp? started;

    private TestApp App => started ??= new TestApp(identityProvider: provider);

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public async ValueTask DisposeAsync()
    {
        if (started is not null)
        {
            await started.DisposeAsync();
        }
        provider.Dispose();
    }

    [Fact]
    public async Task TheLoginPageOffersOnlyTheCompanyAccount()
    {
        await App.AddUserAsync("urgenta@example.com", "Cont de urgență", User.Admin); // cu parolă
        using var browser = App.Browser();

        var page = await (await browser.GetAsync("/login?ReturnUrl=%2Fhistory")).Content.ReadAsStringAsync();
        Assert.Contains("<form action=\"/login/sso?ReturnUrl=%2Fhistory\" method=\"post\">", page, StringComparison.Ordinal);
        Assert.Contains("Intră cu contul firmei", page, StringComparison.Ordinal);
        Assert.Contains("Accesul ți-l dă IT-ul firmei.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Password\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Ține-mă minte", page, StringComparison.Ordinal);

        // parola nu mai deschide nimic, nici cu un cont care o are
        Assert.Equal(HttpStatusCode.NotFound, (await browser.LoginAsync("urgenta@example.com")).StatusCode);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task InAnEmergencyThePasswordFormComesBack()
    {
        await using var app = new TestApp(identityProvider: provider, settings: new Dictionary<string, string> { [SsoOptions.PasswordLoginSetting] = "true" });
        await app.AddUserAsync("urgenta@example.com", "Cont de urgență", User.Admin);
        using var browser = app.Browser();

        var page = await (await browser.GetAsync("/login")).Content.ReadAsStringAsync();
        Assert.Contains("Intră cu contul firmei", page, StringComparison.Ordinal);
        Assert.Contains("Cont local, doar în caz de urgență:", page, StringComparison.Ordinal);
        Assert.Contains("name=\"Password\"", page, StringComparison.Ordinal);

        Assert.Equal("/", (await browser.LoginAsync("urgenta@example.com")).RedirectsTo);
        Assert.Equal("urgenta@example.com", browser.SignedInAs);

        // o sesiune cu parolă iese doar din aplicație: furnizorul poate să nu meargă (de-asta e urgență)
        Assert.Equal("/", (await browser.PostAsync("/logout")).RedirectsTo);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task TheFirstSignInMakesTheAccountWithTheRoleFromTheProvider()
    {
        using var admin = App.Browser();
        var done = await provider.SignInAsync(admin, Admin, "/login/sso?ReturnUrl=%2Fhistory");

        Assert.Equal("/history", done.RedirectsTo); // înapoi la pagina cerută înainte de login
        Assert.Equal("ana.pop@example.com admin", await WhoAmIAsync(admin));
        Assert.Null(admin.SessionExpires); // cookie-ul browserului deschis: fără „Ține-mă minte”
        Assert.Equal(
            """[{"id":1,"name":"Ana Pop","email":"ana.pop@example.com","role":"admin","password_hash":"","login_provider":"https://login.example.com/firma/v2.0","provider_key":"ana-sub"}]""",
            (await UsersAsync()).ToJsonString());

        // rolul din token hotărăște ce poate face: adminul schimbă Setările, dispecerul nu
        using var dispatcher = App.Browser();
        await provider.SignInAsync(dispatcher, Dispatcher);
        Assert.Equal(HttpStatusCode.OK, (await ChangeSettingsAsync(admin)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await ChangeSettingsAsync(dispatcher)).Status);
    }

    [Fact]
    public async Task EachSignInBringsTheNameEmailAndRoleUpToDate()
    {
        using var before = App.Browser();
        await provider.SignInAsync(before, Dispatcher);

        // la furnizor: alt nume, alt email, alt rol; același om (sub)
        using var after = App.Browser();
        await provider.SignInAsync(after, Dispatcher with { Email = "ion.ionescu@firma.example.com", Name = "Ion Ionescu-Pop", Roles = [User.Dispatcher, User.Admin] });

        Assert.Equal("ion.ionescu@firma.example.com admin", await WhoAmIAsync(after));
        var users = await UsersAsync();
        Assert.Single(users);
        Assert.Equal((1L, "Ion Ionescu-Pop", "admin"), (users[0]!["id"]!.GetValue<long>(), users[0]!["name"]!.GetValue<string>(), users[0]!["role"]!.GetValue<string>()));
        Assert.Equal("ion.ionescu@firma.example.com admin", await WhoAmIAsync(before)); // și în sesiunea deschisă dinainte
    }

    [Fact]
    public async Task WithoutARoleNobodyGetsIn()
    {
        using var browser = App.Browser();
        var refused = await provider.SignInAsync(browser, Admin with { Roles = ["Contabil"] }, "/login/sso?ReturnUrl=%2Fhistory");

        Assert.Equal("/login?error=no-role&ReturnUrl=%2Fhistory", refused.RedirectsTo);
        Assert.False(browser.IsSignedIn);
        Assert.Empty(await UsersAsync()); // nici contul nu se face

        var page = await (await browser.GetAsync(refused.RedirectsTo!)).Content.ReadAsStringAsync();
        Assert.Contains(LoginController.SsoErrors["no-role"], page, StringComparison.Ordinal);
        Assert.Contains("<form action=\"/login/sso?ReturnUrl=%2Fhistory\" method=\"post\">", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARoleTakenAwayAtTheProviderKeepsTheAccountOut()
    {
        using var first = App.Browser();
        await provider.SignInAsync(first, Dispatcher);

        using var later = App.Browser();
        Assert.Equal("/login?error=no-role", (await provider.SignInAsync(later, Dispatcher with { Roles = [] })).RedirectsTo);
        Assert.False(later.IsSignedIn);
    }

    [Fact]
    public async Task WithoutAnEmailEntraSendsTheUserPrincipalName()
    {
        using var browser = App.Browser();
        await provider.SignInAsync(browser, new Person("lucrator-sub", null, null, [User.Dispatcher], PreferredUsername: "lucrator.depozit@example.com"));

        Assert.Equal("lucrator.depozit@example.com dispecer", await WhoAmIAsync(browser));
        Assert.Equal("lucrator.depozit", (await UsersAsync())[0]!["name"]!.GetValue<string>()); // fără name: partea dinaintea @
    }

    [Fact]
    public async Task AnAccountWithAPasswordIsLinkedByItsEmail()
    {
        var existing = await App.AddUserAsync("ana.pop@example.com", "Ana", User.Dispatcher);

        // un email pe care furnizorul spune că nu l-a verificat nu ia contul altcuiva
        using var unverified = App.Browser();
        Assert.Equal("/login?error=taken", (await provider.SignInAsync(unverified, Admin with { EmailVerified = false })).RedirectsTo);

        using var browser = App.Browser();
        await provider.SignInAsync(browser, Admin with { Email = "Ana.Pop@Example.com", EmailVerified = true });

        Assert.Equal("Ana.Pop@Example.com admin", await WhoAmIAsync(browser));
        var users = await UsersAsync();
        Assert.Single(users);
        Assert.Equal(existing.Id, users[0]!["id"]!.GetValue<long>()); // același cont: istoricul lui rămâne al lui
        Assert.Equal("ana-sub", users[0]!["provider_key"]!.GetValue<string>());
    }

    [Fact]
    public async Task AnEmailOfAnotherPersonFromTheSameProviderIsRefused()
    {
        using var ana = App.Browser();
        await provider.SignInAsync(ana, Admin);

        using var other = App.Browser();
        var refused = await provider.SignInAsync(other, Dispatcher with { Email = Admin.Email });

        Assert.Equal("/login?error=taken", refused.RedirectsTo);
        Assert.False(other.IsSignedIn);
        Assert.Single(await UsersAsync());

        // și o schimbare de email peste al altui cont
        using var renamed = App.Browser();
        await provider.SignInAsync(renamed, Dispatcher);
        using var again = App.Browser();
        Assert.Equal("/login?error=taken", (await provider.SignInAsync(again, Dispatcher with { Email = Admin.Email })).RedirectsTo);
        Assert.Equal("ion.ionescu@example.com dispecer", await WhoAmIAsync(renamed));
    }

    [Fact]
    public async Task APersonRemadeAtTheProviderGetsInAgainAfterUsersUnlink()
    {
        using var before = App.Browser();
        await provider.SignInAsync(before, Admin);

        // IT-ul l-a șters și l-a făcut din nou (în Entra ID: alt sub, același email)
        using var remade = App.Browser();
        Assert.Equal("/login?error=taken", (await provider.SignInAsync(remade, Admin with { Subject = "ana-noua" })).RedirectsTo);

        var terminal = new TestTerminal();
        Assert.Equal(0, await InstallationCommands.RunAsync(App.Services, ["users", "unlink", "Ana.Pop@example.com"], terminal));
        Assert.Equal(["Contul ana.pop@example.com nu mai e legat de contul firmei; la următoarea intrare se leagă din nou, după email."], terminal.Lines);
        Assert.StartsWith("/login", (await before.GetAsync("/test/whoami")).RedirectsTo, StringComparison.Ordinal); // sesiunea veche s-a închis

        await provider.SignInAsync(remade, Admin with { Subject = "ana-noua" });
        Assert.Equal("ana.pop@example.com admin", await WhoAmIAsync(remade));
        Assert.Equal("ana-noua", (await UsersAsync())[0]!["provider_key"]!.GetValue<string>());

        var unknown = new TestTerminal();
        Assert.Equal(1, await InstallationCommands.RunAsync(App.Services, ["users", "unlink", "nimeni@example.com"], unknown));
        Assert.Equal(["Nu există cont cu emailul nimeni@example.com."], unknown.Errors);
    }

    [Fact]
    public async Task AFirmMovedToAnotherProviderKeepsItsAccounts()
    {
        using (var browser = App.Browser())
        {
            await provider.SignInAsync(browser, Admin);
        }

        // alt furnizor (de pildă de la ADFS la Entra ID): alt emitent, alt sub, același email
        using var entra = new FakeIdentityProvider("https://login.example.com/firma-noua/v2.0");
        await using var moved = new TestApp(identityProvider: entra);
        using var again = moved.Browser();
        await entra.SignInAsync(again, Admin with { Subject = "alt-sub" });

        Assert.Equal("ana.pop@example.com admin", await WhoAmIAsync(again));
        Assert.Equal(
            """[{"login_provider":"https://login.example.com/firma-noua/v2.0","provider_key":"alt-sub","user_id":1},{"login_provider":"https://login.example.com/firma/v2.0","provider_key":"ana-sub","user_id":1}]""",
            (await database.RowsAsync("SELECT login_provider, provider_key, user_id FROM user_logins ORDER BY login_provider")).ToJsonString());
    }

    [Fact]
    public async Task ALockedAccountStaysOutAlsoThroughTheProvider()
    {
        using (var browser = App.Browser())
        {
            await provider.SignInAsync(browser, Admin);
        }
        await database.ExecuteAsync("UPDATE users SET lockout_end = '2099-01-01 00:00:00+02' WHERE email = 'ana.pop@example.com'");

        using var locked = App.Browser();
        Assert.Equal("/login?error=locked", (await provider.SignInAsync(locked, Admin)).RedirectsTo);
    }

    [Fact]
    public async Task TheSessionEndsAfterAShiftEvenWithRequests()
    {
        using var browser = App.Browser();
        await provider.SignInAsync(browser, Dispatcher);

        // o cerere la fiecare oră și jumătate: expirarea de două ore se tot mută mai departe
        var worked = TimeSpan.Zero;
        while (worked + TimeSpan.FromMinutes(90) < SessionCookie.SsoMaxAge)
        {
            App.Clock.Advance(TimeSpan.FromMinutes(90));
            worked += TimeSpan.FromMinutes(90);
            Assert.Equal("ion.ionescu@example.com dispecer", await WhoAmIAsync(browser));
        }

        App.Clock.Advance(SessionCookie.SsoMaxAge - worked);
        Assert.Equal("/login?ReturnUrl=%2Ftest%2Fwhoami", (await browser.GetAsync("/test/whoami")).RedirectsTo);

        // înapoi prin furnizor: o tură nouă
        await provider.SignInAsync(browser, Dispatcher);
        Assert.Equal("ion.ionescu@example.com dispecer", await WhoAmIAsync(browser));
    }

    [Fact]
    public async Task LoggingOutAlsoEndsTheSessionAtTheProvider()
    {
        using var browser = App.Browser();
        await provider.SignInAsync(browser, Dispatcher);

        var logout = await browser.PostAsync("/logout");

        Assert.False(browser.IsSignedIn);
        var end = new Uri(logout.RedirectsTo!);
        Assert.Equal(provider.LogoutEndpoint, end.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(end.Query);
        Assert.Equal(FakeIdentityProvider.ClientId, query["client_id"].ToString());
        Assert.Equal("http://localhost/signout-callback-oidc", query["post_logout_redirect_uri"].ToString());
        // ID token-ul de la intrare, păstrat în sesiune: furnizorul știe pe cine scoate, fără să mai întrebe
        Assert.Equal(provider.LastIdToken, query["id_token_hint"].ToString());

        // furnizorul trimite înapoi; aplicația duce la login
        Assert.Equal("/login", (await browser.GetAsync("/signout-callback-oidc?state=" + Uri.EscapeDataString(query["state"].ToString()))).RedirectsTo);
    }

    [Fact]
    public async Task AFailureAtTheProviderComesBackToTheLoginPage()
    {
        using var browser = App.Browser();
        var challenge = new Uri((await browser.PostAsync("/login/sso")).RedirectsTo!);
        var state = QueryHelpers.ParseQuery(challenge.Query)["state"].ToString();

        // omul a renunțat la furnizor (sau furnizorul l-a refuzat)
        var cancelled = await browser.PostAsync("/signin-oidc", new Dictionary<string, string> { ["error"] = "access_denied", ["state"] = state }, withToken: false);
        Assert.Equal("/login?error=failed", cancelled.RedirectsTo);
        Assert.Contains(LoginController.SsoErrors["failed"], await (await browser.GetAsync(cancelled.RedirectsTo!)).Content.ReadAsStringAsync(), StringComparison.Ordinal);

        // altă eroare la furnizor
        challenge = new Uri((await browser.PostAsync("/login/sso")).RedirectsTo!);
        state = QueryHelpers.ParseQuery(challenge.Query)["state"].ToString();
        var broken = await browser.PostAsync("/signin-oidc", new Dictionary<string, string> { ["error"] = "server_error", ["state"] = state }, withToken: false);
        Assert.Equal("/login?error=failed", broken.RedirectsTo);

        // direct la întoarcere, fără să fi trecut pe la furnizor
        Assert.Equal("/login?error=failed", (await browser.GetAsync("/login/sso/done")).RedirectsTo);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task WithoutSsoThereIsNoWayThroughAProvider()
    {
        await using var app = new TestApp();
        using var browser = app.Browser();

        Assert.Equal(HttpStatusCode.NotFound, (await browser.PostAsync("/login/sso")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/login/sso/done")).StatusCode);
        var page = await (await browser.GetAsync("/login?error=no-role")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Intră cu contul firmei", page, StringComparison.Ordinal);
        Assert.DoesNotContain(LoginController.SsoErrors["no-role"], page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SsoOptions.AuthoritySetting, "https://login.example.com/firma/v2.0", "lipsește Logistics:Sso:ClientId, Logistics:Sso:ClientSecret")]
    [InlineData(SsoOptions.ClientIdSetting, "logistics", "lipsește Logistics:Sso:Authority, Logistics:Sso:ClientSecret")]
    [InlineData(SsoOptions.PasswordLoginSetting, "true", "lipsește Logistics:Sso:Authority, Logistics:Sso:ClientId, Logistics:Sso:ClientSecret")]
    public async Task HalfAConfigurationDoesNotStart(string setting, string value, string missing)
    {
        await using var app = new TestApp(settings: new Dictionary<string, string> { [setting] = value });

        var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());
        Assert.Contains(missing, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheProviderIsOnHttpsOutsideDevelopmentAndCommandsDoNotNeedIt()
    {
        var plain = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [SsoOptions.AuthoritySetting] = "http://localhost:8180/realms/logistics",
            [SsoOptions.ClientIdSetting] = "logistics",
            [SsoOptions.ClientSecretSetting] = "secret",
        }).Build();
        var production = new HostingEnvironment { EnvironmentName = Environments.Production };
        var development = new HostingEnvironment { EnvironmentName = Environments.Development };

        Assert.StartsWith("Logistics:Sso:Authority trebuie să fie o adresă https", Assert.Throws<InvalidOperationException>(() => SsoOptions.Load(plain, production)).Message, StringComparison.Ordinal);
        Assert.True(SsoOptions.Load(plain, development).IsEnabled); // Keycloak local

        // o comandă din terminal (migrate, users create) nu intră în cont: pornește oricum
        var half = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [SsoOptions.ClientIdSetting] = "logistics" }).Build();
        using var services = new ServiceCollection().AddAccounts(half, production, command: true).BuildServiceProvider();
        Assert.False(services.GetRequiredService<SsoOptions>().IsEnabled);
    }

    private static async Task<string> WhoAmIAsync(TestBrowser browser) => await (await browser.GetAsync("/test/whoami")).Content.ReadAsStringAsync();

    private Task<JsonArray> UsersAsync() => database.RowsAsync(
        """
        SELECT users.id, users.name, users.email, users.role, users.password_hash, user_logins.login_provider, user_logins.provider_key
        FROM users LEFT JOIN user_logins ON user_logins.user_id = users.id
        ORDER BY users.id
        """);

    private static async Task<JsonAnswer> ChangeSettingsAsync(TestBrowser browser)
    {
        var settings = (await browser.JsonAsync(HttpMethod.Get, "/api/settings")).Body!["settings"]!.DeepClone();
        settings["company"]!["name"] = "Firma Test SRL";

        return await browser.JsonAsync(HttpMethod.Put, "/api/settings", settings);
    }
}
