using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Settings;
using Logistics.Infrastructure.Accounts;
using Logistics.Web.Accounts;
using Logistics.Web.Tests.Support;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Intrarea prin contul firmei (OpenID Connect), pe tot drumul HTTP: pagina de login (/api/login)
/// și butonul ei, furnizorul de identitate (simulat, <see cref="FakeIdentityProvider"/>), întoarcerea
/// în aplicație și contul din aplicație. Furnizorul hotărăște cine intră și cu ce rol.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class SsoTest(TestDatabase database) : IAsyncLifetime
{
    private static readonly Person Admin = new("ana-sub", "ana.pop@example.com", "Ana Pop", [User.Admin]);

    private static readonly Person Dispatcher = new("ion-sub", "ion.ionescu@example.com", "Ion Ionescu", [User.Dispatcher]);

    private readonly TestApp app = new();

    private FakeIdentityProvider Provider => app.IdentityProvider;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task TheLoginPageOffersOnlyTheCompanyAccount()
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<SettingsStore>();
            await store.SaveAsync((await store.LoadAsync()) with { Company = new Company(Name: "Firma Test SRL") });
        }
        using var browser = app.Browser();

        // pagina de login e a aplicației React; ce arată vine de aici, și fără cont
        var login = await browser.GetJsonAsync("/api/login");
        Assert.Equal("Firma Test SRL", login["company"]!.GetValue<string>());
        Assert.Null(login["error"]);
        Assert.False(login["signedIn"]!.GetValue<bool>());

        // butonul ei duce la furnizor, cu pagina cerută înainte de login
        var challenge = await browser.PostAsync("/login/sso?ReturnUrl=%2Fhistory");
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.StartsWith(Provider.Issuer + "/authorize?", challenge.RedirectsTo, StringComparison.Ordinal);

        // nu există intrare cu emailul și parola: fără sesiune, API-ul răspunde doar 401
        var password = new Dictionary<string, string> { ["Email"] = "admin@example.com", ["Password"] = "o-parola-oarecare" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PostAsync("/login", password)).StatusCode);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task TheLoginPageTellsOnlyAKnownMistakeAndSendsOnSomeoneAlreadyIn()
    {
        using var browser = app.Browser();
        Assert.Equal(LoginController.SsoErrors["no-role"], (await browser.GetJsonAsync("/api/login?error=no-role"))["error"]!.GetValue<string>());
        Assert.Null((await browser.GetJsonAsync("/api/login?error=altceva"))["error"]);

        await Provider.SignInAsync(browser, Admin);
        Assert.True((await browser.GetJsonAsync("/api/login"))["signedIn"]!.GetValue<bool>());
    }

    [Fact]
    public async Task TheFirstSignInMakesTheAccountWithTheRoleFromTheProvider()
    {
        using var admin = app.Browser();
        var done = await Provider.SignInAsync(admin, Admin, "/login/sso?ReturnUrl=%2Fhistory");

        Assert.Equal(TestApp.FrontendOrigin + "/history", done.RedirectsTo); // înapoi la pagina cerută înainte de login
        Assert.Equal("ana.pop@example.com admin", await WhoAmIAsync(admin));
        var id = await database.QueryAsync(db => db.Users.Select(user => user.Id).SingleAsync());
        Assert.Equal(
            $$"""[{"id":{{id}},"name":"Ana Pop","email":"ana.pop@example.com","role":"admin","login_provider":"{{FakeIdentityProvider.DefaultIssuer}}","provider_key":"ana-sub"}]""",
            (await UsersAsync()).ToJsonString());

        // rolul din token hotărăște ce poate face: adminul schimbă Setările, dispecerul nu
        using var dispatcher = app.Browser();
        await Provider.SignInAsync(dispatcher, Dispatcher);
        Assert.Equal(HttpStatusCode.OK, (await ChangeSettingsAsync(admin)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await ChangeSettingsAsync(dispatcher)).Status);
    }

    [Fact]
    public async Task AFailedIdentityInsertRollsBackTheNewAccount()
    {
        using var browser = app.Browser();
        using (database.RefuseInserts<UserLogin>(_ => true))
        {
            using var refused = await Provider.SignInAsync(browser, Admin);
            Assert.Equal(HttpStatusCode.InternalServerError, refused.StatusCode);
            Assert.False(browser.IsSignedIn);
            Assert.Empty(await UsersAsync());
        }

        using var retried = await Provider.SignInAsync(browser, Admin);
        Assert.Equal(TestApp.FrontendOrigin + "/", retried.RedirectsTo);
        Assert.Equal(Admin.Subject, Assert.Single(await UsersAsync())!["provider_key"]!.GetValue<string>());
    }

    [Fact]
    public async Task TwoSimultaneousFirstSignInsUseTheSameAccount()
    {
        await using var other = new TestApp();
        using var first = app.Browser();
        using var second = other.Browser();

        HttpResponseMessage[] responses;
        using (database.MeetBeforeInserting<User>(2))
        {
            // Ambele cereri citesc tabela goală și se așteaptă una pe alta înainte să salveze contul.
            responses = await Task.WhenAll(Provider.SignInAsync(first, Admin), other.IdentityProvider.SignInAsync(second, Admin));
        }

        using var firstResponse = responses[0];
        using var secondResponse = responses[1];
        Assert.Equal(TestApp.FrontendOrigin + "/", firstResponse.RedirectsTo);
        Assert.Equal(TestApp.FrontendOrigin + "/", secondResponse.RedirectsTo);
        Assert.Equal("ana.pop@example.com admin", await WhoAmIAsync(first));
        Assert.Equal("ana.pop@example.com admin", await WhoAmIAsync(second));
        Assert.Equal(Admin.Subject, Assert.Single(await UsersAsync())!["provider_key"]!.GetValue<string>());
    }

    [Fact]
    public async Task ASignInWithAPromotionUpdatesTheProfileAndInvalidatesTheOldSession()
    {
        using var before = app.Browser();
        await Provider.SignInAsync(before, Dispatcher);
        var id = (await UsersAsync())[0]!["id"]!.GetValue<long>();

        // la furnizor: alt nume, alt email, alt rol; același om (sub)
        using var after = app.Browser();
        await Provider.SignInAsync(after, Dispatcher with { Email = "ion.ionescu@firma.example.com", Name = "Ion Ionescu-Pop", Roles = [User.Dispatcher, User.Admin] });

        Assert.Equal("ion.ionescu@firma.example.com admin", await WhoAmIAsync(after));
        var users = await UsersAsync();
        Assert.Single(users);
        Assert.Equal((id, "Ion Ionescu-Pop", "admin"), (users[0]!["id"]!.GetValue<long>(), users[0]!["name"]!.GetValue<string>(), users[0]!["role"]!.GetValue<string>()));
        using var expired = await before.GetAsync("/test/whoami");
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.False(before.IsSignedIn);
    }

    [Fact]
    public async Task ASignInWithADemotionInvalidatesTheOldAdminSession()
    {
        using var before = app.Browser();
        await Provider.SignInAsync(before, Admin);
        Assert.Equal("ana.pop@example.com admin", await WhoAmIAsync(before));
        var oldStamp = await StampAsync();

        using var after = app.Browser();
        await Provider.SignInAsync(after, Admin with { Roles = [User.Dispatcher] });

        Assert.Equal("ana.pop@example.com dispecer", await WhoAmIAsync(after));
        Assert.NotEqual(oldStamp, await StampAsync());
        using var expired = await before.GetAsync("/test/whoami");
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.False(before.IsSignedIn);
    }

    [Fact]
    public async Task WithoutARoleNobodyGetsIn()
    {
        using var browser = app.Browser();
        var refused = await Provider.SignInAsync(browser, Admin with { Roles = ["Contabil"] }, "/login/sso?ReturnUrl=%2Fhistory");

        Assert.Equal(TestApp.FrontendOrigin + "/login?error=no-role&ReturnUrl=%2Fhistory", refused.RedirectsTo);
        Assert.False(browser.IsSignedIn);
        Assert.Empty(await UsersAsync()); // nici contul nu se face
    }

    [Fact]
    public async Task ARoleTakenAwayAtTheProviderKeepsTheAccountOut()
    {
        using var first = app.Browser();
        await Provider.SignInAsync(first, Dispatcher);

        using var later = app.Browser();
        Assert.Equal(TestApp.FrontendOrigin + "/login?error=no-role", (await Provider.SignInAsync(later, Dispatcher with { Roles = [] })).RedirectsTo);
        Assert.False(later.IsSignedIn);
    }

    [Fact]
    public async Task WithoutAnEmailEntraSendsTheUserPrincipalName()
    {
        using var browser = app.Browser();
        await Provider.SignInAsync(browser, new Person("lucrator-sub", null, null, [User.Dispatcher], PreferredUsername: "lucrator.depozit@example.com"));

        Assert.Equal("lucrator.depozit@example.com dispecer", await WhoAmIAsync(browser));
        Assert.Equal("lucrator.depozit", (await UsersAsync())[0]!["name"]!.GetValue<string>()); // fără name: partea dinaintea @
    }

    [Fact]
    public async Task AnUnlinkedAccountCannotBeClaimedByEmail()
    {
        var existing = await app.AddUserAsync("ana.pop@example.com", "Ana", User.Dispatcher); // fără legătură cu furnizorul

        using var browser = app.Browser();
        using var refused = await Provider.SignInAsync(browser, Admin with { Email = "Ana.Pop@Example.com" });

        Assert.Equal(TestApp.FrontendOrigin + "/login?error=taken", refused.RedirectsTo);
        Assert.False(browser.IsSignedIn);
        var user = Assert.Single(await UsersAsync())!;
        Assert.Equal(existing.Id, user["id"]!.GetValue<long>());
        Assert.Equal(User.Dispatcher, user["role"]!.GetValue<string>());
        Assert.Null(user["provider_key"]);
    }

    [Fact]
    public async Task AnEmailOfAnotherPersonFromTheSameProviderIsRefused()
    {
        using var ana = app.Browser();
        await Provider.SignInAsync(ana, Admin);

        using var other = app.Browser();
        var refused = await Provider.SignInAsync(other, Dispatcher with { Email = Admin.Email });

        Assert.Equal(TestApp.FrontendOrigin + "/login?error=taken", refused.RedirectsTo);
        Assert.False(other.IsSignedIn);
        Assert.Single(await UsersAsync());

        // și o schimbare de email peste al altui cont
        using var renamed = app.Browser();
        await Provider.SignInAsync(renamed, Dispatcher);
        using var again = app.Browser();
        Assert.Equal(TestApp.FrontendOrigin + "/login?error=taken", (await Provider.SignInAsync(again, Dispatcher with { Email = Admin.Email })).RedirectsTo);
        Assert.Equal("ion.ionescu@example.com dispecer", await WhoAmIAsync(renamed));
    }

    [Fact]
    public async Task ARecreatedIdentityDoesNotInheritTheExistingAccount()
    {
        using var original = app.Browser();
        await Provider.SignInAsync(original, Admin);

        // IT-ul l-a șters și l-a făcut din nou (în Entra ID: alt sub, același email)
        using var remade = app.Browser();
        Assert.Equal(TestApp.FrontendOrigin + "/login?error=taken", (await Provider.SignInAsync(remade, Admin with { Subject = "ana-noua" })).RedirectsTo);
        Assert.False(remade.IsSignedIn);
        Assert.Equal(Admin.Subject, Assert.Single(await UsersAsync())!["provider_key"]!.GetValue<string>());
    }

    [Fact]
    public async Task TheSameSubjectFromAnotherIssuerIsADifferentIdentity()
    {
        using (var browser = app.Browser())
        {
            await Provider.SignInAsync(browser, Admin);
        }

        using var entra = new FakeIdentityProvider(FakeIdentityProvider.OtherIssuer);
        await using var moved = new TestApp(identityProvider: entra);
        using var again = moved.Browser();
        using var refused = await entra.SignInAsync(again, Admin);
        Assert.Equal(TestApp.FrontendOrigin + "/login?error=taken", refused.RedirectsTo);
        Assert.False(again.IsSignedIn);
        Assert.Single(await UsersAsync());

        using var signedIn = await entra.SignInAsync(again, Admin with { Email = "ana.pop@firma-noua.example.com" });
        Assert.Equal(TestApp.FrontendOrigin + "/", signedIn.RedirectsTo);
        Assert.Equal("ana.pop@firma-noua.example.com admin", await WhoAmIAsync(again));
        var links = await database.RowsAsync(db => db.UserLogins.OrderBy(login => login.UserId).Select(login => new { login.LoginProvider, login.ProviderKey, login.UserId }));
        Assert.Equal(
            [(Provider.Issuer, Admin.Subject), (entra.Issuer, Admin.Subject)],
            links.Select(link => (link!["login_provider"]!.GetValue<string>(), link["provider_key"]!.GetValue<string>())));
        Assert.NotEqual(links[0]!["user_id"]!.GetValue<long>(), links[1]!["user_id"]!.GetValue<long>());
    }

    [Fact]
    public async Task LoggingOutAlsoEndsTheSessionAtTheProvider()
    {
        using var browser = app.Browser();
        await Provider.SignInAsync(browser, Dispatcher);

        var logout = await browser.PostAsync("/logout");

        Assert.False(browser.IsSignedIn);
        var end = new Uri(logout.RedirectsTo!);
        Assert.Equal(Provider.LogoutEndpoint, end.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(end.Query);
        Assert.Equal(FakeIdentityProvider.ClientId, query["client_id"].ToString());
        Assert.Equal("http://localhost/signout-callback-oidc", query["post_logout_redirect_uri"].ToString());
        // ID token-ul de la intrare, păstrat în sesiune: furnizorul știe pe cine scoate, fără să mai întrebe
        Assert.Equal(Provider.LastIdToken, query["id_token_hint"].ToString());

        // furnizorul trimite înapoi; aplicația duce la login
        Assert.Equal(TestApp.FrontendOrigin + "/login", (await browser.GetAsync("/signout-callback-oidc?state=" + Uri.EscapeDataString(query["state"].ToString()))).RedirectsTo);
    }

    [Fact]
    public async Task AFailureAtTheProviderComesBackToTheLoginPage()
    {
        using var browser = app.Browser();
        var challenge = new Uri((await browser.PostAsync("/login/sso")).RedirectsTo!);
        var state = QueryHelpers.ParseQuery(challenge.Query)["state"].ToString();

        // omul a renunțat la furnizor (sau furnizorul l-a refuzat)
        var cancelled = await browser.PostAsync("/signin-oidc", new Dictionary<string, string> { ["error"] = "access_denied", ["state"] = state }, fromApp: false);
        Assert.Equal(TestApp.FrontendOrigin + "/login?error=failed", cancelled.RedirectsTo);
        Assert.Equal(LoginController.SsoErrors["failed"], (await browser.GetJsonAsync("/api/login?error=failed"))["error"]!.GetValue<string>());

        // altă eroare la furnizor
        challenge = new Uri((await browser.PostAsync("/login/sso")).RedirectsTo!);
        state = QueryHelpers.ParseQuery(challenge.Query)["state"].ToString();
        var broken = await browser.PostAsync("/signin-oidc", new Dictionary<string, string> { ["error"] = "server_error", ["state"] = state }, fromApp: false);
        Assert.Equal(TestApp.FrontendOrigin + "/login?error=failed", broken.RedirectsTo);

        // direct la întoarcere, fără să fi trecut pe la furnizor
        Assert.Equal(TestApp.FrontendOrigin + "/login?error=failed", (await browser.GetAsync("/login/sso/done")).RedirectsTo);
        Assert.False(browser.IsSignedIn);
    }

    [Theory]
    [InlineData(SsoOptions.AuthoritySetting, "lipsește Logistics:Sso:Authority.")]
    [InlineData(SsoOptions.ClientIdSetting, "lipsește Logistics:Sso:ClientId.")]
    [InlineData(SsoOptions.ClientSecretSetting, "lipsește Logistics:Sso:ClientSecret.")]
    public async Task WithoutTheProviderTheAppDoesNotStart(string setting, string missing)
    {
        await using var unconfigured = new TestApp(settings: new Dictionary<string, string> { [setting] = "" });

        var error = Assert.Throws<InvalidOperationException>(() => unconfigured.CreateClient());
        Assert.StartsWith("Se intră doar prin contul firmei, iar furnizorul de identitate nu e configurat: " + missing, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAuthorityMustIdentifyASpecificEntraTenantOverHttps()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [SsoOptions.AuthoritySetting] = FakeIdentityProvider.DefaultIssuer,
            [SsoOptions.ClientIdSetting] = "logistics",
            [SsoOptions.ClientSecretSetting] = "secret",
        }).Build();

        Assert.Equal(FakeIdentityProvider.DefaultIssuer, SsoOptions.Load(configuration).Authority);
        const string domainAuthority = "https://login.microsoftonline.com/firma.onmicrosoft.com/v2.0";
        configuration[SsoOptions.AuthoritySetting] = domainAuthority + "/";
        Assert.Equal(domainAuthority, SsoOptions.Load(configuration).Authority);

        foreach (var authority in new[]
        {
            "http://login.microsoftonline.com/firma.onmicrosoft.com/v2.0",
            "https://login.example.com/firma.onmicrosoft.com/v2.0",
            "https://login.microsoftonline.com.example.com/firma.onmicrosoft.com/v2.0",
            "https://login.microsoftonline.com/common/v2.0",
            "https://login.microsoftonline.com/organizations/v2.0",
            "https://login.microsoftonline.com/consumers/v2.0",
            "https://login.microsoftonline.com/9188040d-6c67-4c5b-b112-36a304b66dad/v2.0",
            "https://login.microsoftonline.com/firma.onmicrosoft.com",
        })
        {
            configuration[SsoOptions.AuthoritySetting] = authority;
            Assert.StartsWith("Logistics:Sso:Authority trebuie să fie adresa unui tenant Microsoft Entra ID", Assert.Throws<InvalidOperationException>(() => SsoOptions.Load(configuration)).Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TerminalCommandsDoNotNeedTheEntraConfiguration()
    {
        var none = new ConfigurationBuilder().Build();
        using var services = new ServiceCollection().AddAccounts(none, command: true).BuildServiceProvider();
        Assert.Null(services.GetService<SsoOptions>());
    }

    private static async Task<string> WhoAmIAsync(TestBrowser browser) => await (await browser.GetAsync("/test/whoami")).Content.ReadAsStringAsync();

    // conturile, fiecare cu legătura lui la furnizor (sau null)
    private Task<JsonArray> UsersAsync() => database.RowsAsync(db =>
        from user in db.Users
        join login in db.UserLogins on user.Id equals login.UserId into logins
        from login in logins.DefaultIfEmpty()
        orderby user.Id
        select new { user.Id, user.Name, user.Email, user.Role, login!.LoginProvider, login.ProviderKey });

    private Task<string> StampAsync() => database.QueryAsync(db => db.Users.Select(user => user.SecurityStamp).SingleAsync());

    private static async Task<JsonAnswer> ChangeSettingsAsync(TestBrowser browser)
    {
        var settings = (await browser.JsonAsync(HttpMethod.Get, "/api/settings")).Body!["settings"]!.DeepClone();
        settings["company"]!["name"] = "Firma Test SRL";

        return await browser.JsonAsync(HttpMethod.Put, "/api/settings", settings);
    }
}
