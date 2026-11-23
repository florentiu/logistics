using Logistics.Inbound.Domain;
using Logistics.Platform.Modules;
using Logistics.Warehouse.Attention;
using Logistics.Warehouse.Domain;
using Logistics.Warehouse.Infrastructure;
using Logistics.Warehouse.Search;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Warehouse;

/// <summary>
/// Depozit: stocul pe locații, depozitarea din recepție pe rafturi, culegerea comenzilor,
/// locațiile (blocate sau nu) și registrul mișcărilor. Logica: Domain/.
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
        new(Area.Warehouse, "warehouse", "Stoc", "building-warehouse", 10, key: "k"),
        new(Area.Warehouse, "warehouse/putaway", "Depozitare", "package-import", 20, key: "d"),
        new(Area.Warehouse, "warehouse/picking", "Culegere", "list-check", 25, key: "g"),
        new(Area.Warehouse, "warehouse/locations", "Locații", "grid-dots", 30, key: "l"),
        new(Area.Warehouse, "warehouse/moves", "Mișcări", "arrows-exchange", 40, key: "u"),
    ];

    public override IReadOnlyList<Type> Search => [typeof(StockSearchSource)];

    public override IReadOnlyList<Type> Attention => [typeof(StockAttention)];
}
