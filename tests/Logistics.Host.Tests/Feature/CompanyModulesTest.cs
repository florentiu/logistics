using System.Net;
using Logistics.Host.Infrastructure;
using Logistics.Host.Modules;
using Logistics.Host.Tests.Support;
using Logistics.Host.Tests.Unit;
using Logistics.Platform.Modules;

namespace Logistics.Host.Tests.Feature;

/// <summary>
/// Modulele firmei (comanda <c>modules</c>): un modul oprit nu există
/// pentru firmă (404, nici în căutare), oprirea unui modul îi oprește și pe cei care au nevoie
/// de el, iar platforma nu se poate opri. Meniul fără modulul oprit e în <see cref="PagesTest"/>;
/// linkurile din paginile modulelor vin cu ele.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class CompanyModulesTest(TestDatabase database) : IAsyncLifetime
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
    public async Task AStoppedModuleIsGoneForTheCompany()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");
        var orders = "/api/orders?from=2026-11-17T00:00:00&to=2026-11-19T00:00:00";

        Assert.Equal(0, await RunAsync("--disable", "orders"));

        var gone = await browser.JsonAsync(HttpMethod.Get, orders);
        Assert.Equal(HttpStatusCode.NotFound, gone.Status);
        Assert.Equal(404, gone.Body!["status"]!.GetValue<int>()); // ProblemDetails
        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/search?q=cmd-3000")).Body!["groups"]!.AsArray()); // nici în căutare
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Status); // platforma rămâne

        Assert.Equal(0, await RunAsync("--enable", "orders"));
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Get, orders)).Status);
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM settings WHERE name = 'modules'")); // cu toate pornite: „toate”
    }

    [Fact]
    public async Task StoppingPlanningStopsWhatNeedsIt()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");

        Assert.Equal(0, await RunAsync("--disable", "planning"));

        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Get, "/api/routes?p=26.1,44.4;25.6,45.6")).Status);
        // căutarea caută doar în modulele pornite: vehiculele (flota are nevoie de planificare) lipsesc, comenzile rămân
        var plate = Logistics.Tests.Support.TestData.Fleet()[0].Plate;
        Assert.DoesNotContain("Vehicule", (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=" + Uri.EscapeDataString(plate))).Body!["groups"]!.AsArray().Select(g => g!["title"]!.GetValue<string>()));
        Assert.Equal("Comenzi", (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=cmd-3000")).Body!["groups"]![0]!["title"]!.GetValue<string>());
        // nici ce e de rezolvat de la planificare
        Assert.DoesNotContain(
            (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().Select(i => i!["key"]!.GetValue<string>()),
            k => k.StartsWith("planning.", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Get, "/api/settings")).Status); // setările sunt ale platformei
    }

    [Fact]
    public async Task StartingAModuleStartsWhatItNeedsAndStoppingOneStopsWhatNeedsIt()
    {
        // modulele de test din ModulesTest: labels → plan → orders
        var terminal = new TestTerminal();
        Assert.Equal(0, await RunAsync(terminal, ModulesTest.FakeModules(), disable: ["plan"]));
        Assert.Equal("""["orders","labels","log"]""", await database.ValueAsync<string>("SELECT value FROM settings WHERE name = 'modules'"));
        Assert.Contains("labels  Labels  oprit   plan", terminal.Lines, StringComparer.Ordinal); // îi lipsește planul

        Assert.Equal(0, await RunAsync(terminal, ModulesTest.FakeModules(), disable: ["orders", "log"]));
        Assert.Equal(0, await RunAsync(terminal, ModulesTest.FakeModules(), enable: ["labels"])); // cu plan și orders
        Assert.Equal("""["orders","plan","labels"]""", await database.ValueAsync<string>("SELECT value FROM settings WHERE name = 'modules'"));

        terminal = new TestTerminal();
        Assert.Equal(0, await RunAsync(terminal, ModulesTest.FakeModules(), all: true));
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM settings WHERE name = 'modules'"));
        Assert.Equal(
            [
                "Modul   Nume    Stare   Are nevoie de",
                "base    Base    pornit  (mereu pornit)",
                "orders  Orders  pornit",
                "plan    Plan    pornit  orders",
                "labels  Labels  pornit  plan",
                "log     Log     pornit",
            ],
            terminal.Lines);
    }

    [Fact]
    public async Task ThePlatformCannotBeStoppedAndUnknownModulesAreRefused()
    {
        var terminal = new TestTerminal();
        Assert.Equal(1, await RunAsync(terminal, "--disable", "platform"));
        Assert.Equal(1, await RunAsync(terminal, "--enable", "nimic"));

        Assert.Equal(
            [
                "Module necunoscute sau care nu se pot opri: platform. Modulele: inbound, warehouse, orders, planning, fleet, labels, shipping, loading, history.",
                "Module necunoscute sau care nu se pot opri: nimic. Modulele: inbound, warehouse, orders, planning, fleet, labels, shipping, loading, history.",
            ],
            terminal.Errors);
        Assert.Equal(1, await RunAsync(terminal, "--company", "acme")); // o opțiune necunoscută
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM settings WHERE name = 'modules'"));
    }

    private Task<int> RunAsync(params string[] options) => RunAsync(new TestTerminal(), options);

    private Task<int> RunAsync(TestTerminal terminal, params string[] options) => InstallationCommands.RunAsync(app.Services, ["modules", .. options], terminal);

    private Task<int> RunAsync(TestTerminal terminal, IReadOnlyList<Module> modules, string[]? enable = null, string[]? disable = null, bool all = false)
    {
        var choice = new ModuleChoice(database.Database);

        return new CompanyModulesCommand(new EnabledModules(new ModuleCatalog(modules), choice.LoadAsync), choice).RunAsync(enable ?? [], disable ?? [], all, terminal);
    }
}
