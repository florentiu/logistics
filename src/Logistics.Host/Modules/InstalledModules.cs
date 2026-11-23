using Logistics.Fleet;
using Logistics.History;
using Logistics.Host.Platform;
using Logistics.Inbound;
using Logistics.Labels;
using Logistics.Loading;
using Logistics.Orders;
using Logistics.Planning;
using Logistics.Platform.Modules;
using Logistics.Shipping;
using Logistics.Warehouse;

namespace Logistics.Host.Modules;

/// <summary>
/// Modulele platformei. Un modul nou: clasa lui aici. Ordinea e drumul mărfii (sosiri, depozit,
/// comenzi, planificare, flotă, foi, expedieri, încărcare) și contează pentru pagina principală
/// (primul modul pornit care are una). Ce module are firma: <c>dotnet Logistics.Host.dll modules</c>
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
