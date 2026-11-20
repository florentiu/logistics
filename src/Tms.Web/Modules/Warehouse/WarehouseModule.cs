using Tms.Inbound;
using Tms.Warehouse;
using Tms.Web.Modules.Warehouse.Attention;
using Tms.Web.Modules.Warehouse.Infrastructure;

namespace Tms.Web.Modules.Warehouse;

/// <summary>
/// Depozit: stocul pe locații, depozitarea din recepție pe rafturi, culegerea comenzilor,
/// locațiile (blocate sau nu) și registrul mișcărilor. Nucleul: Tms.Warehouse.
/// </summary>
public sealed class WarehouseModule : Module
{
    public override string Id => "warehouse";

    public override string Title => "Depozit";

    public override IReadOnlyList<string> Requires => ["inbound", "orders"]; // marfa intră din recepțiile Sosirilor și se culege pentru comenzi

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<IWarehouseRepository, DbWarehouseRepository>();
        services.AddSingleton<IPickRepository, DbPickRepository>();
        services.AddScoped<WarehouseService>();
        services.AddScoped<PickingService>();
        services.AddScoped<IReceiptObserver, StockOnReceipt>(); // la recepție: marfa bună intră în stoc
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Warehouse, "warehouse", "Stoc", """<path d="M3 21V8l9-5 9 5v13"/><path d="M7 21v-9h10v9M7 15h10M7 18h10"/>""", 10, key: "k"),
        new(Area.Warehouse, "warehouse/putaway", "Depozitare", """<path d="M4 20h16M6 20V10h12v10"/><path d="M12 3v9M8.5 8.5 12 12l3.5-3.5"/>""", 20, key: "d"),
        new(Area.Warehouse, "warehouse/picking", "Culegere", """<path d="M4 7h16v13H4zM4 7l2-4h12l2 4"/><path d="M9 12l2 2 4-4"/>""", 25, key: "g"),
        new(Area.Warehouse, "warehouse/locations", "Locații", """<rect x="3" y="3" width="18" height="18"/><path d="M3 9h18M3 15h18M9 3v18M15 3v18"/>""", 30, key: "l"),
        new(Area.Warehouse, "warehouse/moves", "Mișcări", """<path d="M4 7h13l-3-3M20 17H7l3 3"/>""", 40, key: "u"),
    ];

    public override IReadOnlyList<Type> Search => [typeof(StockSearchSource)];

    public override IReadOnlyList<Type> Attention => [typeof(StockAttention)];
}
