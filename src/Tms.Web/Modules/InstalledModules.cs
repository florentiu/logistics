using Tms.Web.Modules.Fleet;
using Tms.Web.Modules.History;
using Tms.Web.Modules.Inbound;
using Tms.Web.Modules.Labels;
using Tms.Web.Modules.Loading;
using Tms.Web.Modules.Orders;
using Tms.Web.Modules.Planning;
using Tms.Web.Modules.Platform;
using Tms.Web.Modules.Shipping;
using Tms.Web.Modules.Warehouse;

namespace Tms.Web.Modules;

/// <summary>
/// Modulele platformei. Un modul nou: clasa lui aici. Ordinea e drumul mărfii (sosiri, depozit,
/// comenzi, planificare, flotă, foi, expedieri, încărcare) și contează pentru pagina principală
/// (primul modul pornit care are una). Ce module are firma: <c>dotnet Tms.Web.dll modules</c>
/// (implicit, toate).
/// </summary>
public static class InstalledModules
{
    public static IReadOnlyList<Module> All() =>
    [
        new PlatformModule(),
        new InboundModule(),
        new WarehouseModule(),
        new OrdersModule(),
        new PlanningModule(),
        new FleetModule(),
        new LabelsModule(),
        new ShippingModule(),
        new LoadingModule(),
        new HistoryModule(),
    ];
}
