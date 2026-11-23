using Logistics.Host.Modules;
using Logistics.Platform.Attention;
using Logistics.Platform.Modules;
using Logistics.Platform.Search;

namespace Logistics.Host.Tests.Unit;

/// <summary>
/// Registrul modulelor: ce e pornit (alegerea firmei și dependențele), meniul pe secțiuni,
/// căutarea, ce e de rezolvat, pagina principală, bara de status și ce nu se poate configura
/// (dependențe greșite, pagini cu aceeași adresă sau scurtătură).
/// </summary>
public sealed class ModulesTest
{
    [Fact]
    public async Task AModuleIsOnWhenChosenAndEverythingItNeedsIsOn()
    {
        var all = Registry(null);
        Assert.Equal(["base", "orders", "plan", "labels", "log"], (await all.EnabledAsync()).Select(m => m.Id));

        var chosen = Registry(["orders", "labels", "log"]); // „plan” oprit: „labels” are nevoie de el
        Assert.True(await chosen.IsEnabledAsync("base")); // nu poate fi oprit
        Assert.True(await chosen.IsEnabledAsync("orders"));
        Assert.False(await chosen.IsEnabledAsync("plan"));
        Assert.False(await chosen.IsEnabledAsync("labels"));
        Assert.False(await chosen.IsEnabledAsync("nu-exista"));
        Assert.Equal(["base", "orders", "log"], (await chosen.EnabledAsync()).Select(m => m.Id));
    }

    [Fact]
    public async Task MenuSearchAttentionHomeAndStatusBarComeOnlyFromModulesThatAreOn()
    {
        var all = Registry(null);
        Assert.Equal(["orders", "plan", "log", "settings"], (await all.MenuAsync()).Select(i => i.Url)); // pe secțiuni, apoi după loc, nu după listă
        Assert.Equal([typeof(NothingFound)], await all.SearchSourcesAsync());
        Assert.Equal([typeof(NothingToSolve)], await all.AttentionSourcesAsync());
        Assert.Equal("~/Views/Plan/Dashboard.cshtml", await all.HomeAsync());
        Assert.Equal(["plan"], await all.StatusProvidersAsync());

        var noPlan = Registry(["orders", "log"]);
        Assert.Equal(["orders", "log", "settings"], (await noPlan.MenuAsync()).Select(i => i.Url));
        Assert.Equal([typeof(NothingFound)], await noPlan.SearchSourcesAsync());
        Assert.Empty(await noPlan.AttentionSourcesAsync());
        Assert.Null(await noPlan.HomeAsync());
        Assert.Empty(await noPlan.StatusProvidersAsync());

        Assert.Empty(await Registry(["log"]).SearchSourcesAsync());
    }

    [Fact]
    public async Task TheChoiceIsReadOncePerRequest()
    {
        var reads = 0;
        var modules = new EnabledModules(new ModuleCatalog(FakeModules()), _ =>
        {
            reads++;

            return Task.FromResult<IReadOnlyList<string>?>(["orders"]);
        });

        await modules.EnabledAsync();
        await modules.MenuAsync();
        Assert.Equal(1, reads);
    }

    public static TheoryData<string, Module[]> Mistakes => new()
    {
        { "de două ori", [new Fake("a"), new Fake("a")] },
        { "care nu e în", [new Fake("a", requires: ["lipsa"])] },
        { "în cerc", [new Fake("a", requires: ["b"]), new Fake("b", requires: ["a"])] },
        { "a două module", [new Fake("a", menu: [new(Area.Transport, "x", "X", "")]), new Fake("b", menu: [new(Area.Transport, "x", "Y", "")])] },
        { "de două pagini", [new Fake("a", menu: [new(Area.Transport, "x", "X", "", key: "x"), new(Area.Transport, "y", "Y", "", key: "x")])] },
    };

    [Theory]
    [MemberData(nameof(Mistakes))]
    public void ConfigurationMistakesAreCaughtAtStart(string message, Module[] modules)
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ModuleCatalog(modules));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRealModulesFollowTheGoods()
    {
        // platforma, apoi drumul mărfii: sosiri, depozit, comenzi, planificare, flotă, foi, expedieri, încărcare
        Assert.Equal(["platform", "inbound", "warehouse", "orders", "planning", "fleet", "labels", "shipping", "loading", "history"], new ModuleCatalog(InstalledModules.All()).All.Select(m => m.Id));
    }

    [Fact]
    public void ShortcutsAreReadableAndTheHomeKeyIsReserved()
    {
        Assert.Equal("G C", new MenuItem(Area.Transport, "orders", "Comenzi", "", key: "c").Shortcut);
        Assert.Equal("", new MenuItem(Area.Transport, "orders", "Comenzi", "").Shortcut);

        foreach (var (key, message) in new[] { ("A", "literă mică"), ("cc", "literă mică"), ("1", "literă mică"), (MenuItem.HomeKey, "paginii principale") })
        {
            Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => new MenuItem(Area.Transport, "orders", "Comenzi", "", key: key)).Message, StringComparison.Ordinal);
        }
        foreach (var url in new[] { "/", "", "/orders", "orders/" })
        {
            Assert.Contains("fără „/” la capete", Assert.Throws<InvalidOperationException>(() => new MenuItem(Area.Transport, url, "Comenzi", "")).Message, StringComparison.Ordinal);
        }
    }

    private static EnabledModules Registry(IReadOnlyList<string>? chosen) =>
        new(new ModuleCatalog(FakeModules()), _ => Task.FromResult(chosen));

    /// <summary>Modulele de test: base (mereu pornit), orders, plan (are nevoie de orders), labels (de plan), log.</summary>
    public static Module[] FakeModules() =>
    [
        new Fake("base", optional: false, menu: [new(Area.Administration, "settings", "Setări", "")]),
        new Fake("orders", menu: [new(Area.Transport, "orders", "Comenzi", "", 10, key: "c")], search: [typeof(NothingFound)]),
        new Fake("plan", requires: ["orders"], menu: [new(Area.Transport, "plan", "Plan", "", 20)], status: ["plan"], home: "~/Views/Plan/Dashboard.cshtml", attention: [typeof(NothingToSolve)]),
        new Fake("labels", requires: ["plan"]),
        new Fake("log", menu: [new(Area.Transport, "log", "Istoric", "", 50)]),
    ];

    /// <summary>Un modul de test: doar ce declară.</summary>
    public sealed class Fake(
        string id,
        IReadOnlyList<string>? requires = null,
        bool optional = true,
        IReadOnlyList<MenuItem>? menu = null,
        IReadOnlyList<string>? status = null,
        string? home = null,
        IReadOnlyList<Type>? search = null,
        IReadOnlyList<Type>? attention = null) : Module
    {
        public override string Id => id;

        public override string Title => char.ToUpperInvariant(id[0]) + id[1..];

        public override IReadOnlyList<string> Requires => requires ?? [];

        public override bool Optional => optional;

        public override IReadOnlyList<MenuItem> Menu => menu ?? [];

        public override IReadOnlyList<string> StatusBar => status ?? [];

        public override string? Home => home;

        public override IReadOnlyList<Type> Search => search ?? [];

        public override IReadOnlyList<Type> Attention => attention ?? [];
    }

    /// <summary>O sursă de căutare care nu găsește nimic: pentru registru contează doar că e declarată.</summary>
    public sealed class NothingFound : ISearchSource
    {
        public string Title => "Nimic";

        public Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SearchHit>>([]);
    }

    /// <summary>Nimic de rezolvat: pentru registru contează doar că e declarată.</summary>
    public sealed class NothingToSolve : IAttentionSource
    {
        public Task<IReadOnlyList<AttentionItem>> ItemsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AttentionItem>>([]);
    }
}
