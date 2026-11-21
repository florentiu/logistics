using Logistics.Web.Modules.Fleet;
using Logistics.Web.Modules.History;
using Logistics.Web.Modules.Inbound;
using Logistics.Web.Modules.Labels;
using Logistics.Web.Modules.Loading;
using Logistics.Web.Modules.Orders;
using Logistics.Web.Modules.Planning;
using Logistics.Web.Modules.Platform;
using Logistics.Web.Modules.Shipping;
using Logistics.Web.Modules.Warehouse;

namespace Logistics.Web.Modules;

/// <summary>
/// Modulele platformei. Un modul nou: clasa lui aici. Ordinea e drumul mărfii (sosiri, depozit,
/// comenzi, planificare, flotă, foi, expedieri, încărcare) și contează pentru pagina principală
/// (primul modul pornit care are una). Ce module are firma: <c>dotnet Logistics.Web.dll modules</c>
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
