using System.Net;
using System.Text.RegularExpressions;
using Logistics.Settings;
using Logistics.Web.Modules;
using Logistics.Web.Shell;
using Logistics.Web.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Fereastra paginilor (bara de sus, taburile, panoul cu toate paginile, bara de status), pagina
/// principală, Setările, Planificarea, Cursele, Vehiculele, loginul și paginile de eroare, prin
/// HTTP: cine vede ce, lista „De rezolvat” și meniul după modulele pornite. Celelalte pagini ale
/// modulelor au testele lor.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class PagesTest(TestDatabase database) : IAsyncLifetime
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
    public async Task GuestSeesOnlyTheLoginPage()
    {
        using var browser = app.Browser();
        foreach (var page in new[] { "/", "/settings" }) // logo-ul se vede și fără cont (SettingsApiTest)
        {
            Assert.Equal("/login?ReturnUrl=" + Uri.EscapeDataString(page), (await browser.GetAsync(page)).RedirectsTo);
        }

        var login = await TextAsync(browser, "/login");
        Assert.Contains("<title>Autentificare · Logistics</title>", login, StringComparison.Ordinal);
        Assert.Contains("Intră în cont", login, StringComparison.Ordinal);
        Assert.Contains("<form action=\"/login\" method=\"post\">", login, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(login, "name=\"__RequestVerificationToken\""));
        Assert.DoesNotContain("id=\"shell\"", login, StringComparison.Ordinal); // fără fereastra aplicației
    }

    [Fact]
    public async Task TheLoginPageShowsTheMistakeOnceAndKeepsWhatWasTyped()
    {
        using var browser = app.Browser();
        var answer = await browser.LoginAsync("admin@example.com", "gresita-gresita", remember: true, path: "/login?ReturnUrl=%2Fsettings");

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var refused = await answer.Content.ReadAsStringAsync();
        Assert.Contains($"<div>{Logistics.Web.Accounts.LoginController.Failed}</div>", refused, StringComparison.Ordinal);
        Assert.Contains("value=\"admin@example.com\"", refused, StringComparison.Ordinal);
        Assert.Contains("name=\"Remember\" value=\"true\" checked=\"checked\"", refused, StringComparison.Ordinal);
        Assert.Contains("<form action=\"/login?ReturnUrl=%2Fsettings\" method=\"post\">", refused, StringComparison.Ordinal); // tot spre pagina cerută

        var again = await TextAsync(browser, "/login");
        Assert.DoesNotContain("alert-danger", again, StringComparison.Ordinal); // doar în răspunsul la încercarea greșită
        Assert.Contains("name=\"Email\" inputmode=\"email\" autocomplete=\"email\" required", again, StringComparison.Ordinal);
        Assert.DoesNotContain("checked", again, StringComparison.Ordinal);

        // doar adrese din aplicație
        Assert.Contains("<form action=\"/login\" method=\"post\">", await TextAsync(browser, "/login?ReturnUrl=https%3A%2F%2Fexample.com%2F"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheLoginPageShowsTheCompany()
    {
        using var browser = app.Browser();
        Assert.Matches("<span class=\"brand-mark\">Logistics</span>\\s*</div>", await TextAsync(browser, "/login")); // fără nume

        await CompanyAsync(new Company(Name: "Firma Test SRL"));
        Assert.Contains("<span class=\"brand-mark\">Logistics</span>Firma Test SRL", await TextAsync(browser, "/login"), StringComparison.Ordinal);

        await CompanyAsync(new Company(Name: "Firma Test SRL", LogoFile: "logo-firma.png", LogoVersion: 7));
        Assert.Contains("<img src=\"/company-logo?v=7\" alt=\"Firma Test SRL\">", await TextAsync(browser, "/login"), StringComparison.Ordinal);
        await CompanyAsync(new Company(LogoFile: "logo-firma.png", LogoVersion: 7));
        Assert.Contains("<img src=\"/company-logo?v=7\" alt=\"Logo\">", await TextAsync(browser, "/login"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SomeoneLoggedInIsSentHomeFromTheLoginPage()
    {
        using var browser = await LoginAsync("admin@example.com");

        Assert.Equal("/", (await browser.GetAsync("/login")).RedirectsTo);
    }

    [Fact]
    public async Task TheShellShowsTheSectionAndItsPagesAsTabs()
    {
        using var browser = await LoginAsync("admin@example.com");

        var page = await TextAsync(browser, "/planning");
        var bar = Between(page, "id=\"shell\"", "id=\"switcher\"");
        var tabs = Between(page, "id=\"tabbar\"", "id=\"content\"");
        Assert.Contains("href=\"/orders\" class=\"shell-section\" aria-current=\"true\">Transport</a>", bar); // secțiunea curentă
        Assert.Equal(3, Count(bar, "class=\"shell-section\"")); // Sosiri, Depozit și Transport; Administrarea e în meniul contului
        Assert.Contains("href=\"/inbound\" class=\"shell-section\" aria-current=\"false\">Sosiri</a>", bar);
        Assert.Contains("href=\"/warehouse\" class=\"shell-section\" aria-current=\"false\">Depozit</a>", bar);
        Assert.Contains("<span>Transport</span>", bar); // pe ecrane înguste
        Assert.Contains("href=\"/settings\" class=\"dropdown-item\" aria-current=\"false\">", bar);
        Assert.Contains("<strong>Șef Test</strong><span>Administrator</span>", bar);
        Assert.Contains("<span>admin@example.com · Administrator</span>", bar);
        Assert.Contains("<span class=\"avatar\" aria-hidden=\"true\">ȘT</span>", bar);
        foreach (var sibling in new[] { "orders", "trips", "shipments", "labels", "vehicles", "history" })
        {
            Assert.Contains($"href=\"/{sibling}\" class=\"tab\" data-label=", tabs);
        }
        Assert.Contains("href=\"/planning\" class=\"tab\" data-label=\"Planificare\" aria-current=\"page\" title=\"Planificare · G P\">Planificare</a>", tabs);
        Assert.Contains("<h1 class=\"tabbar-title\">Planificare</h1>", tabs);
        Assert.Contains("<title>Planificare · Logistics</title>", page);

        // Administrarea are taburile ei
        var settings = await TextAsync(browser, "/settings");
        Assert.Contains("aria-label=\"Paginile din Administrare\"", Between(settings, "id=\"tabbar\"", "id=\"content\""));
        Assert.Contains("href=\"/settings\" class=\"tab\" data-label=\"Setări\" aria-current=\"page\" title=\"Setări · G S\">Setări</a>", settings);
        Assert.Contains("href=\"/settings\" class=\"dropdown-item is-current\" aria-current=\"page\">", Between(settings, "id=\"shell\"", "id=\"switcher\""));
        Assert.DoesNotContain("aria-current=\"true\"", Between(settings, "id=\"shell\"", "id=\"switcher\"")); // nu e în bara de sus

        // panoul principal nu e în nicio secțiune: are titlul, fără taburi
        var home = await TextAsync(browser, "/");
        Assert.DoesNotContain("class=\"tab\"", Between(home, "id=\"tabbar\"", "id=\"content\""));
        Assert.Contains("<h1 class=\"tabbar-title\">Panou principal</h1>", home);
        Assert.DoesNotContain("aria-current=\"true\"", Between(home, "id=\"shell\"", "id=\"switcher\""));
        Assert.Contains("<span>Panou principal</span>\n", Between(home, "class=\"shell-picker\"", "class=\"shell-search\""));
    }

    [Fact]
    public async Task PagesRender()
    {
        using var browser = await LoginAsync("admin@example.com");

        // toate paginile modulelor, cu titlul lor
        foreach (var path in new[]
        {
            "/", "/inbound", "/inbound/docks", "/inbound/issues", "/warehouse", "/warehouse/putaway", "/warehouse/picking",
            "/warehouse/locations", "/warehouse/moves", "/orders", "/orders?method=flota&q=SRL", "/planning", "/trips", "/vehicles", "/labels", "/shipments", "/warehouse/loading", "/history", "/shipments?status=in_transit&q=x&carrier=curier", "/settings",
        })
        {
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(path)).StatusCode);
        }
    }

    [Fact]
    public async Task ThePlanningPagesAreDrawnByTheirScripts()
    {
        using var browser = await LoginAsync("dispecer@example.com");

        var planning = await TextAsync(browser, "/planning");
        Assert.Contains("<div class=\"board-page\" data-module=\"planning\">", planning);
        Assert.Contains("aria-describedby=\"planning-checks planning-error\" disabled>Confirmă planul</button>", planning);
        Assert.Contains("Grup de transport</label>", planning);
        Assert.Contains("<div class=\"board-map\" data-ref=\"map\" hidden></div>", planning);

        var trips = await TextAsync(browser, "/trips");
        Assert.Contains("<div class=\"trips-page\" data-module=\"trips\">", trips);
        Assert.Contains("aria-label=\"Vizualizare curse\"", trips);
        Assert.Contains("id=\"trips-details\"", trips);
        Assert.Contains("<div class=\"trips-map\" data-ref=\"map\"></div>", trips);
        Assert.DoesNotContain("etransport", trips, StringComparison.OrdinalIgnoreCase); // fără e-Transport

        var vehicles = await TextAsync(browser, "/vehicles");
        Assert.Contains("<div class=\"planner\" data-module=\"vehicles\">", vehicles);
        Assert.Contains("din <a href=\"/planning\">Planificare</a>.", vehicles);
        Assert.Contains("aria-label=\"Unghiul de vizualizare\"", vehicles);
        Assert.Contains("aria-label=\"Ordinea opririlor\"", vehicles);
        Assert.Contains("<title>Vehicule · Logistics</title>", vehicles);

        // fără Flotă, fără Vehicule; fără Planificare, nici Planificare, nici Curse (nici Flotă, care are nevoie de ea)
        await ChooseAsync(["inbound", "warehouse", "orders", "planning"]);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/vehicles")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/trips")).StatusCode);
        await ChooseAsync(["inbound", "warehouse", "orders", "fleet"]);
        foreach (var path in new[] { "/planning", "/trips", "/vehicles" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(path)).StatusCode);
        }
    }

    [Fact]
    public async Task TheSwitcherListsEveryPageWithItsShortcut()
    {
        using var browser = await LoginAsync("admin@example.com");
        var switcher = Between(await TextAsync(browser, "/settings"), "id=\"switcher\"", "id=\"tabbar\"");

        Assert.Contains("href=\"/\" data-page=\"Panou principal\" data-key=\"a\" aria-current=\"false\">", switcher);
        Assert.Contains("<kbd class=\"kbd\">G A</kbd>", switcher);
        foreach (var (url, key) in new[]
        {
            ("inbound", "o"), ("inbound/docks", "m"), ("inbound/issues", "n"), ("warehouse", "k"), ("warehouse/putaway", "d"),
            ("warehouse/picking", "g"), ("warehouse/loading", "b"), ("warehouse/locations", "l"), ("warehouse/moves", "u"),
            ("orders", "c"), ("planning", "p"), ("trips", "r"), ("shipments", "e"), ("labels", "f"), ("vehicles", "v"),
            ("history", "i"), ("settings", "s"),
        })
        {
            Assert.Matches($"href=\"/{Regex.Escape(url)}\"[^>]* data-key=\"{key}\"", switcher);
        }
        Assert.Contains("<kbd class=\"kbd\">G C</kbd>", switcher);
        Assert.Contains("<h2>Transport</h2>\n        <p>Comenzi, plan, curse, expedieri</p>", switcher);
        Assert.Contains("href=\"/orders\" data-page=\"Comenzi\" data-section=\"Transport\" data-key=\"c\" aria-current=\"false\">", switcher);
        Assert.Contains("href=\"/settings\" data-page=\"Setări\" data-section=\"Administrare\" data-key=\"s\" aria-current=\"page\">", switcher);

        // pe panoul principal, el e pagina curentă
        Assert.Contains("data-page=\"Panou principal\" data-key=\"a\" aria-current=\"page\">", await TextAsync(browser, "/"));
    }

    [Fact]
    public async Task EveryPageHasTheStatusBarWithCompanyAndVersion()
    {
        await CompanyAsync(new Company(Name: "Firma Test SRL"));
        using var browser = await LoginAsync("admin@example.com");

        foreach (var page in new[] { "/", "/orders", "/planning", "/trips", "/vehicles", "/labels", "/history", "/settings" })
        {
            var html = await TextAsync(browser, page);
            var bar = html[html.IndexOf("id=\"statusbar\"", StringComparison.Ordinal)..];
            Assert.Contains("data-providers=\"planning\"", bar); // starea vie o pune Assets/statusbar.js
            Assert.Contains("data-ref=\"live\"", bar);
            Assert.Contains("<span>Se încarcă…</span>", bar);
            Assert.Contains("<span class=\"statusbar-item\">Firma Test SRL</span>", bar);
            Assert.Contains("<span class=\"statusbar-item\">Logistics 0.1</span>", bar);
            Assert.DoesNotContain("data-ref=\"phase\"", html); // etapa zilei nu mai e dublată în pagini
        }

        // Antetul afișează numele firmei, inclusiv când are o siglă configurată.
        var shell = Between(await TextAsync(browser, "/settings"), "id=\"shell\"", "class=\"shell-sections\"");
        Assert.Contains("aria-label=\"Panou principal · Firma Test SRL\" title=\"Panou principal · G A\"", shell);
        Assert.Contains("<span class=\"shell-company\" aria-hidden=\"true\">Firma Test SRL</span>", shell);
        Assert.DoesNotContain("brand-mark", shell, StringComparison.Ordinal);
        await CompanyAsync(new Company(Name: "Firma Test SRL", LogoFile: "logo-firma.png", LogoVersion: 3));
        var shellWithLogoConfigured = Between(await TextAsync(browser, "/settings"), "id=\"shell\"", "class=\"shell-sections\"");
        Assert.Contains("<span class=\"shell-company\" aria-hidden=\"true\">Firma Test SRL</span>", shellWithLogoConfigured);
        Assert.DoesNotContain("company-logo", shellWithLogoConfigured, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheVersionComesFromTheInstallation()
    {
        await using var installed = new TestApp(settings: new Dictionary<string, string> { [PageFrames.VersionSetting] = "2.3" });
        using var browser = installed.Browser();
        await browser.LoginAsync("admin@example.com");

        Assert.Contains("<span class=\"statusbar-item\">Logistics 2.3</span>", await TextAsync(browser, "/settings"));
    }

    [Fact]
    public async Task WithoutACompanyNameOrStatusProvidersTheBarsHaveLess()
    {
        await database.ExecuteAsync("DELETE FROM settings WHERE name = 'planning'");
        await ChooseAsync(["inbound"]); // fără planificare: nimic în stânga barei de status
        using var browser = await LoginAsync("admin@example.com");

        var html = await TextAsync(browser, "/settings");
        var bar = html[html.IndexOf("id=\"statusbar\"", StringComparison.Ordinal)..];
        Assert.Contains("data-providers=\"\"", bar);
        Assert.DoesNotContain("Se încarcă", bar);
        Assert.Equal(1, Count(bar, "class=\"statusbar-item\"")); // doar versiunea
        Assert.DoesNotContain("class=\"shell-brand\"", html);
        Assert.DoesNotContain("shell-company", html);
    }

    [Fact]
    public async Task TheHomePageIsThePlanningDashboardWithTheAttentionList()
    {
        using var browser = await LoginAsync("admin@example.com");

        var home = await TextAsync(browser, "/");
        Assert.Contains("data-module=\"dashboard\"", home);
        Assert.Contains("data-module=\"attention\"", home);
        Assert.Contains("data-attention", home);
        Assert.Contains("<title>Panou principal · Logistics</title>", home);

        var settings = await TextAsync(browser, "/settings");
        Assert.Contains("data-attention", settings); // excepțiile: pe orice pagină
        Assert.DoesNotContain("data-module=\"attention\"", settings); // lista mare: doar pe panou
    }

    [Fact]
    public async Task WithoutPlanningTheHomePageLeadsToTheFirstPage()
    {
        using var browser = await LoginAsync("admin@example.com");

        await ChooseAsync(["orders", "fleet"]);
        Assert.Equal("/orders", (await browser.GetAsync("/")).RedirectsTo);
        Assert.DoesNotContain("data-page=\"Panou principal\"", await TextAsync(browser, "/settings")); // nici în panou

        await ChooseAsync([]); // doar platforma
        Assert.Equal("/settings", (await browser.GetAsync("/")).RedirectsTo);
    }

    [Fact]
    public async Task AStoppedModuleIsGoneFromTheMenuAndTheLinks()
    {
        using var browser = await LoginAsync("admin@example.com");
        var all = await TextAsync(browser, "/settings");
        Assert.Contains("<meta name=\"modules\" content=\"platform inbound warehouse orders planning fleet labels shipping loading history\">", all);
        Assert.Contains("href=\"/labels\"", all);

        await ChooseAsync(["inbound", "warehouse", "orders", "planning", "fleet", "shipping", "loading", "history"]);
        var page = await TextAsync(browser, "/settings");
        Assert.DoesNotContain("href=\"/labels\"", page); // nici în meniu, nici în taburi
        Assert.Contains("href=\"/history\"", page);
        Assert.Contains("<meta name=\"modules\" content=\"platform inbound warehouse orders planning fleet shipping loading history\">", page); // pentru linkurile din JS
    }

    [Fact]
    public async Task ThePageHeadHasTheAddressTheTokenAndTheInterface()
    {
        using var browser = await LoginAsync("admin@example.com");
        var head = Between(await TextAsync(browser, "/settings"), "<head>", "</head>");

        Assert.Contains("<meta name=\"base-url\" content=\"/\">", head);
        Assert.Matches("<meta name=\"request-verification-token\" content=\"[^\"]{20,}\">", head);
        Assert.Contains($"<link rel=\"stylesheet\" href=\"/build/{TestApp.MainStyle}\"><script type=\"module\" src=\"/build/{TestApp.MainScript}\"></script>", head);

        // fișierele interfeței: și fără cont (pagina de login le folosește)
        using var guest = app.Browser();
        var style = await guest.GetAsync("/build/" + TestApp.MainStyle);
        Assert.Equal(HttpStatusCode.OK, style.StatusCode);
        Assert.Equal(".app{display:grid}", await style.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OnlyTheAdministratorCanChangeTheSettingsPage()
    {
        using var dispatcher = await LoginAsync("dispecer@example.com");
        var readOnly = await TextAsync(dispatcher, "/settings");
        Assert.Contains("Setările le poate schimba doar un administrator.", readOnly);
        Assert.Contains("<fieldset disabled=\"disabled\">", readOnly);
        Assert.Contains("data-module=\"settings\"", readOnly);
        Assert.Contains("aria-label=\"Secțiuni setări\"", readOnly);
        Assert.DoesNotContain("data-action=\"defaults\"", readOnly);

        using var admin = await LoginAsync("admin@example.com");
        var editable = await TextAsync(admin, "/settings");
        Assert.DoesNotContain("doar un administrator", editable);
        Assert.Contains("<fieldset>", editable);
        Assert.Contains("data-action=\"defaults\"", editable);
    }

    [Fact]
    public async Task ErrorsHaveTheirPagesButNotInTheApi()
    {
        using var browser = await LoginAsync("dispecer@example.com");

        var missing = await browser.GetAsync("/nu-exista");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var page = await missing.Content.ReadAsStringAsync();
        Assert.Contains("<title>Nu am găsit pagina · Logistics</title>", page);
        Assert.Contains("<div class=\"caps mb-2\">Eroare 404</div>", page);
        Assert.Contains("Adresa nu există sau a fost mutată.", page);
        Assert.Contains("<a class=\"btn btn-primary\" href=\"/\">Înapoi la panou</a>", page);
        Assert.Contains($"/build/{TestApp.MainScript}", page);

        var forbidden = await browser.GetAsync("/test/admin");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Contains("Pagina asta e doar pentru administrator.", await forbidden.Content.ReadAsStringAsync());

        var expired = await browser.PostAsync("/logout", withToken: false); // fără tokenul antiforgery
        Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
        Assert.Contains("Reîncarcă pagina și încearcă din nou.", await expired.Content.ReadAsStringAsync());
        Assert.True(browser.IsSignedIn);

        // în API, ProblemDetails în loc de pagină
        var api = await browser.JsonAsync(HttpMethod.Get, "/api/nu-exista");
        Assert.Equal((HttpStatusCode.NotFound, 404), (api.Status, api.Body!["status"]!.GetValue<int>()));
        var denied = await browser.JsonAsync(HttpMethod.Delete, "/api/settings");
        Assert.Equal((HttpStatusCode.Forbidden, 403), (denied.Status, denied.Body!["status"]!.GetValue<int>()));
    }

    [Fact]
    public async Task TooManyLoginsHaveTheirPage()
    {
        using var browser = app.Browser();
        for (var attempt = 1; attempt <= Logistics.Web.Accounts.LoginLimiter.AttemptsPerMinute; attempt++)
        {
            await browser.LoginAsync("nimeni@example.com", "gresita-gresita");
        }

        var blocked = await browser.LoginAsync("nimeni@example.com");
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.InRange(blocked.RetryAfterSeconds ?? 0, 1, 60);
        var page = await blocked.Content.ReadAsStringAsync();
        Assert.Contains("<title>Prea multe încercări · Logistics</title>", page);
        Assert.Contains("Eroare 429", page);
    }

    [Fact]
    public async Task AnInstallationShowsAnErrorPageInsteadOfTheException()
    {
        using var browser = await LoginAsync("admin@example.com");

        var broken = await browser.GetAsync("/test/broken");
        Assert.Equal(HttpStatusCode.InternalServerError, broken.StatusCode);
        var page = await broken.Content.ReadAsStringAsync();
        Assert.Contains("<title>Ceva n-a mers · Logistics</title>", page);
        Assert.Contains("A apărut o eroare pe server.", page);
        Assert.DoesNotContain("Pagina de test s-a stricat", page);

        // în API, ProblemDetails fără excepție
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

    [Fact]
    public async Task TheErrorPagesAreNotAddressesToOpen()
    {
        using var browser = await LoginAsync("admin@example.com");

        foreach (var path in new[] { "/errors/500", "/errors/404" })
        {
            var page = await browser.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
            Assert.Contains("Nu am găsit pagina", await page.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    private async Task<TestBrowser> LoginAsync(string email)
    {
        var browser = app.Browser();
        await browser.LoginAsync(email);

        return browser;
    }

    private async Task CompanyAsync(Company company)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<SettingsStore>();
        await store.SaveAsync((await store.LoadAsync()) with { Company = company });
    }

    private async Task ChooseAsync(IReadOnlyList<string> modules) =>
        await new ModuleChoice(database.Database).SaveAsync(modules);

    private static async Task<string> TextAsync(TestBrowser browser, string path)
    {
        var response = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync();
    }

    private static string Between(string html, string from, string to)
    {
        var start = html.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Lipsește {from}");
        var end = html.IndexOf(to, start, StringComparison.Ordinal);
        Assert.True(end >= 0, $"Lipsește {to}");

        return html[start..end];
    }

    private static int Count(string html, string what) => Regex.Count(html, Regex.Escape(what));
}
