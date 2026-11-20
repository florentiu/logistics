using System.Net;
using Tms.Web.Accounts;
using Tms.Web.Modules;
using Tms.Web.Tests.Support;
using Tms.Web.Tests.Unit;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Modulele firmei (din <c>tests/Feature/CompanyModulesTest.php</c>): un modul oprit nu există
/// pentru firmă (404, nici în căutare), oprirea unui modul îi oprește și pe cei care au nevoie
/// de el, iar platforma nu se poate opri. Meniul fără modulul oprit e în <see cref="PagesTest"/>;
/// linkurile din paginile modulelor vin cu ele.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class CompanyModulesTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TmsApp app = new();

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
        var orders = "/api/orders?from=" + Uri.EscapeDataString("2026-11-17 00:00:00") + "&to=" + Uri.EscapeDataString("2026-11-18 23:59:59");

        Assert.Equal(0, await RunAsync(new Terminal(), "--opreste=orders"));

        var gone = await browser.JsonAsync(HttpMethod.Get, orders);
        Assert.Equal(HttpStatusCode.NotFound, gone.Status);
        Assert.Equal("""{"error":"Pagina nu există."}""", gone.Text);
        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/search?q=cmd-3000")).Body!["groups"]!.AsArray()); // nici în căutare
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Status); // platforma rămâne

        Assert.Equal(0, await RunAsync(new Terminal(), "--porneste=orders"));
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Get, orders)).Status);
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM settings WHERE name = 'modules'")); // cu toate pornite: „toate”
    }

    [Fact]
    public async Task StoppingPlanningStopsWhatNeedsIt()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");

        Assert.Equal(0, await RunAsync(new Terminal(), "--opreste=planning"));

        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Get, "/api/routes?p=26.1,44.4;25.6,45.6")).Status);
        // căutarea caută doar în modulele pornite: vehiculele (flota are nevoie de planificare) lipsesc, comenzile rămân
        var plate = Tms.Tests.Support.TestData.Fleet()[0].GetString("plate");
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
        var terminal = new Terminal();
        Assert.Equal(0, await RunAsync(terminal, ModulesTest.FakeModules(), "--opreste=plan"));
        Assert.Equal("""["orders","labels","log"]""", await database.ValueAsync<string>("SELECT value FROM settings WHERE name = 'modules'"));
        Assert.Contains("| labels | Labels | oprit  |", terminal.Infos[0], StringComparison.Ordinal); // îi lipsește planul

        Assert.Equal(0, await RunAsync(terminal, ModulesTest.FakeModules(), "--opreste=orders", "--opreste=log"));
        Assert.Equal(0, await RunAsync(terminal, ModulesTest.FakeModules(), "--porneste=labels")); // cu plan și orders
        Assert.Equal("""["orders","plan","labels"]""", await database.ValueAsync<string>("SELECT value FROM settings WHERE name = 'modules'"));

        Assert.Equal(0, await RunAsync(terminal, ModulesTest.FakeModules(), "--toate"));
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM settings WHERE name = 'modules'"));
        Assert.Equal(
            """
            +--------+--------+--------+----------------+
            | Modul  | Nume   | Stare  | Are nevoie de  |
            +--------+--------+--------+----------------+
            | base   | Base   | pornit | (mereu pornit) |
            | orders | Orders | pornit |                |
            | plan   | Plan   | pornit | orders         |
            | labels | Labels | pornit | plan           |
            | log    | Log    | pornit |                |
            +--------+--------+--------+----------------+
            """,
            terminal.Infos[^1].ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task ThePlatformCannotBeStoppedAndUnknownModulesAreRefused()
    {
        var terminal = new Terminal();
        Assert.Equal(1, await RunAsync(terminal, "--opreste=platform"));
        Assert.Equal(1, await RunAsync(terminal, "--porneste=nimic"));
        Assert.Equal(1, await RunAsync(terminal, "--firma=acme"));

        Assert.Equal(
            [
                "Module necunoscute sau care nu se pot opri: platform. Modulele: inbound, warehouse, orders, planning, fleet, labels, shipping, loading, history.",
                "Module necunoscute sau care nu se pot opri: nimic. Modulele: inbound, warehouse, orders, planning, fleet, labels, shipping, loading, history.",
                "Folosire: tms:module [--porneste=modul] [--opreste=modul] [--toate]",
            ],
            terminal.Errors);
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM settings WHERE name = 'modules'"));
    }

    private Task<int> RunAsync(Terminal terminal, params string[] args) => RunAsync(terminal, InstalledModules.All(), args);

    private Task<int> RunAsync(Terminal terminal, IReadOnlyList<Module> modules, params string[] args)
    {
        var choice = new ModuleChoice(database.Database);

        return new CompanyModulesCommand(new EnabledModules(new ModuleCatalog(modules), choice.LoadAsync), choice).RunAsync(args, terminal);
    }

    private sealed class Terminal : ITerminal
    {
        public List<string> Infos { get; } = [];

        public List<string> Errors { get; } = [];

        public string Secret(string question) => throw new InvalidOperationException("Comanda nu cere parole.");

        public void Info(string message) => Infos.Add(message);

        public void Error(string message) => Errors.Add(message);
    }
}
