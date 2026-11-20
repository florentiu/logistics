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
/// Modulele platformei (în Laravel: config/modules.php). Un modul nou: clasa lui aici.
/// Ordinea contează pentru pagina principală (primul modul pornit care are una).
/// Ce module are firma: <c>dotnet Tms.Web.dll tms:module</c> (implicit, toate).
/// </summary>
/// <remarks>
/// Ordinea din Laravel: platform, inbound, warehouse, orders, planning, fleet, labels,
/// etransport, shipping, loading, history. e-Transport nu se portează (hotărât pe 20.11.2026).
/// </remarks>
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
