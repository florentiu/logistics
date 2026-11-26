using Logistics.Web.Shell;

namespace Logistics.Web.Tests.Unit;

/// <summary>
/// Navigarea aplicației (<see cref="Menu"/>): secțiunile din bara de sus și din meniul contului,
/// taburile fiecărei secțiuni, pagina și secțiunea de la o adresă, adresele și scurtăturile.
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
    public void InboundWarehouseAndTransportAreInTheBarAndAdministrationInTheAccountMenu()
    {
        var navigation = Navigation.Default;

        Assert.Equal([Area.Inbound, Area.Warehouse, Area.Transport], navigation.Bar.Select(s => s.Area)); // în ordinea drumului mărfii
        Assert.Equal([Area.Administration], navigation.Account.Select(s => s.Area));
        Assert.Equal(["inbound", "inbound/docks", "inbound/issues", "containers", "load-plans"], Urls(navigation.Bar[0]));
        Assert.Equal(["warehouse", "warehouse/putaway", "warehouse/picking", "warehouse/loading", "warehouse/locations", "warehouse/layout", "warehouse/moves"], Urls(navigation.Bar[1]));
        Assert.Equal(["orders", "planning", "trips", "shipments", "labels", "history"], Urls(navigation.Bar[2]));
        Assert.Equal(["settings"], Urls(navigation.Account[0]));
    }

    [Fact]
    public void EveryAddressBelongsToItsPageAndSection()
    {
        var navigation = Navigation.Default;

        Assert.Equal(Area.Transport, navigation.SectionOf("planning")?.Area);
        Assert.Equal(Area.Warehouse, navigation.SectionOf("warehouse/loading/v1")?.Area); // încărcarea 3D a unei mașini
        Assert.Equal("warehouse/loading", navigation.PageAt("warehouse/loading/v1")?.Url);
        Assert.Null(navigation.PageAt("vehicles")); // adresa veche doar redirecționează
        Assert.Equal(Area.Administration, navigation.SectionOf("settings")?.Area);
        Assert.Equal("labels", navigation.PageAt("labels/order/CMD-1")?.Url); // ce e sub pagină ține de pagină
        Assert.Equal("inbound/docks", navigation.PageAt("inbound/docks")?.Url); // nu „inbound”, pagina de deasupra
        Assert.Equal("inbound", navigation.PageAt("inbound/receive/7")?.Url);
        Assert.Equal("containers", navigation.PageAt("containers/MRSU6859427")?.Url); // un container ține de Containere
        Assert.Equal(Area.Inbound, navigation.SectionOf("containers/sources")?.Area);
        Assert.Equal("warehouse/locations", navigation.PageAt("warehouse/locations/counts/3")?.Url); // inventarul ține de locații
        Assert.Null(navigation.SectionOf("/")); // panoul principal nu e în nicio secțiune
        Assert.Null(navigation.SectionOf("nu-exista"));
    }

    /// <summary>
    /// Regula de design: o secțiune are cel mult 7 taburi. Una care crește peste se împarte în
    /// două secțiuni (un caz nou în <see cref="Area"/>).
    /// </summary>
    [Fact]
    public void NoSectionHasMoreThanSevenTabs()
    {
        foreach (var section in Navigation.Default.Sections)
        {
            Assert.True(section.Pages.Count <= 7, $"Secțiunea {section.Area.Title} are prea multe pagini: împarte-o.");
        }
    }

    private static IEnumerable<string> Urls(Section section) => section.Pages.Select(p => p.Url);

    /// <summary>Două pagini nu au aceeași adresă sau aceeași scurtătură.</summary>
    [Fact]
    public void EveryPageHasItsOwnAddressAndShortcut()
    {
        Assert.Equal(Menu.All.Count, Menu.All.Select(page => page.Url).Distinct().Count());
        var keys = Menu.All.Where(page => page.Key is not null).Select(page => page.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }
}
