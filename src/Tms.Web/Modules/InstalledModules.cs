using Tms.Web.Modules.Orders;
using Tms.Web.Modules.Platform;

namespace Tms.Web.Modules;

/// <summary>
/// Modulele platformei (în Laravel: config/modules.php). Un modul nou: clasa lui aici.
/// Ordinea contează pentru pagina principală (primul modul pornit care are una).
/// Ce module are firma: <c>dotnet Tms.Web.dll tms:module</c> (implicit, toate).
/// </summary>
/// <remarks>
/// Ordinea din Laravel: platform, inbound, warehouse, orders, planning, fleet, labels,
/// etransport, shipping, loading, history. Modulele se adaugă pe rând, pe măsură ce se portează.
/// </remarks>
public static class InstalledModules
{
    public static IReadOnlyList<Module> All() =>
    [
        new PlatformModule(),
        new OrdersModule(),
    ];
}
