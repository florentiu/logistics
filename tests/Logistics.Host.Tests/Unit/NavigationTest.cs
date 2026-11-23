using Logistics.Host.Modules;
using Logistics.Host.Shell;
using Logistics.Platform.Modules;


namespace Logistics.Host.Tests.Unit;

/// <summary>
/// Navigarea, cu modulele reale: secțiunile din bara de
/// sus și din meniul contului, taburile fiecărei secțiuni, pagina și secțiunea de la o adresă.
/// Scurtăturile sunt în <see cref="ModulesTest"/>.
/// </summary>
public sealed class NavigationTest
{
    [Fact]
    public void APageAndWhatIsUnderItAreActive()
    {
        Assert.True(Navigation.IsActive("labels", "labels"));
        Assert.True(Navigation.IsActive("labels", "/labels/order/CMD-1"));
        Assert.False(Navigation.IsActive("labels", "labelsx"));
        Assert.False(Navigation.IsActive("labels", "/"));
    }

    [Fact]
    public async Task InboundWarehouseAndTransportAreInTheBarAndAdministrationInTheAccountMenu()
    {
        var navigation = await AllAsync();

        Assert.Equal([Area.Inbound, Area.Warehouse, Area.Transport], navigation.Bar.Select(s => s.Area)); // în ordinea drumului mărfii
        Assert.Equal([Area.Administration], navigation.Account.Select(s => s.Area));
        Assert.Equal(["inbound", "inbound/docks", "inbound/issues"], Urls(navigation.Bar[0]));
        Assert.Equal(["warehouse", "warehouse/putaway", "warehouse/picking", "warehouse/loading", "warehouse/locations", "warehouse/moves"], Urls(navigation.Bar[1]));
        Assert.Equal(["orders", "planning", "trips", "shipments", "labels", "vehicles", "history"], Urls(navigation.Bar[2]));
        Assert.Equal(["settings"], Urls(navigation.Account[0]));
    }

    [Fact]
    public async Task EveryAddressBelongsToItsPageAndSection()
    {
        var navigation = await AllAsync();

        Assert.Equal(Area.Transport, navigation.SectionOf("planning")?.Area);
        Assert.Equal(Area.Transport, navigation.SectionOf("vehicles")?.Area);
        Assert.Equal(Area.Administration, navigation.SectionOf("settings")?.Area);
        Assert.Equal("labels", navigation.PageAt("labels/order/CMD-1")?.Url); // ce e sub pagină ține de pagină
        Assert.Equal("inbound/docks", navigation.PageAt("inbound/docks")?.Url); // nu „inbound”, pagina de deasupra
        Assert.Equal("inbound", navigation.PageAt("inbound/receive/7")?.Url);
        Assert.Null(navigation.SectionOf("/")); // panoul principal nu e în nicio secțiune
        Assert.Null(navigation.SectionOf("nu-exista"));
    }

    [Fact]
    public async Task TheHomePageExistsAndOtherwiseLeadsToTheFirstPage()
    {
        var navigation = await AllAsync();

        Assert.True(navigation.HasHome);
        Assert.Equal("inbound", navigation.FirstPage?.Url);

        // fără secțiunile din bara de sus: prima pagină din meniul contului; fără pagini, nimic
        Assert.Equal("settings", new Navigation([new(Area.Administration, "settings", "Setări", "")], hasHome: false).FirstPage?.Url);
        Assert.Null(new Navigation([], hasHome: false).FirstPage);
    }

    /// <summary>
    /// Regula de design: o secțiune are cel mult 7 taburi. Una care crește peste se împarte în
    /// două secțiuni (un caz nou în <see cref="Area"/>).
    /// </summary>
    [Fact]
    public async Task NoSectionHasMoreThanSevenTabs()
    {
        foreach (var section in (await AllAsync()).Sections)
        {
            Assert.True(section.Pages.Count <= 7, $"Secțiunea {section.Area.Title} are prea multe pagini: împarte-o.");
        }
    }

    private static Task<Navigation> AllAsync() =>
        Navigation.ForAsync(new EnabledModules(new ModuleCatalog(InstalledModules.All()), _ => Task.FromResult<IReadOnlyList<string>?>(null)));

    private static IEnumerable<string> Urls(Section section) => section.Pages.Select(p => p.Url);
}
