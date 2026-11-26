namespace Logistics.Web.Shell;

/// <summary>Paginile din navigare, pe secțiuni (în ordinea secțiunilor, apoi a locului din secțiune).</summary>
public static class Menu
{
    public static IReadOnlyList<MenuItem> All { get; } =
    [
        .. new MenuItem[]
        {
            new(Area.Inbound, "inbound", "Sosiri", "truck-delivery", 10, key: "o"),
            new(Area.Inbound, "inbound/docks", "Rampe", "door", 20, key: "m"),
            new(Area.Inbound, "inbound/issues", "Neconformități", "file-alert", 30, key: "n"),
            new(Area.Inbound, "containers", "Containere", "ship", 40, key: "t"),
            new(Area.Inbound, "load-plans", "Simulări încărcare", "packages", 50, key: "j"),
            new(Area.Warehouse, "warehouse", "Stoc", "building-warehouse", 10, key: "k"),
            new(Area.Warehouse, "warehouse/putaway", "Depozitare", "package-import", 20, key: "d"),
            new(Area.Warehouse, "warehouse/picking", "Culegere", "list-check", 25, key: "g"),
            new(Area.Warehouse, "warehouse/loading", "Încărcare", "truck-loading", 27, key: "b"),
            new(Area.Warehouse, "warehouse/locations", "Locații", "grid-dots", 30, key: "l"),
            new(Area.Warehouse, "warehouse/layout", "Configurație", "layout-grid", 35, key: "h"),
            new(Area.Warehouse, "warehouse/moves", "Mișcări", "arrows-exchange", 40, key: "u"),
            new(Area.Transport, "orders", "Comenzi", "clipboard-list", 10, key: "c"),
            new(Area.Transport, "planning", "Planificare", "calendar-event", 20, key: "p"),
            new(Area.Transport, "trips", "Curse", "route", 30, key: "r"),
            new(Area.Transport, "shipments", "Expedieri", "package", 35, key: "e"),
            new(Area.Transport, "labels", "Foi colete", "tag", 40, key: "f"),
            new(Area.Transport, "history", "Istoric", "history", 50, key: "i"),
            new(Area.Administration, "settings", "Setări", "settings", 10, key: "s"),
        }.OrderBy(item => item.Area).ThenBy(item => item.Order),
    ];
}
