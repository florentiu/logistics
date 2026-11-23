using Logistics.Orders.Domain;
using Logistics.Orders.Infrastructure;
using Logistics.Orders.Search;
using Logistics.Platform.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Orders;

/// <summary>Comenzi: comenzile primite (tabelul cu filtre), API-ul lor și căutarea după număr. Logica: Domain/.</summary>
public sealed class OrdersModule : Module
{
    public override string Id => "orders";

    public override string Title => "Comenzi";

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<IOrderRepository, DbOrderRepository>();
        services.AddSingleton<IOrderSearch, OrderSearch>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "orders", "Comenzi", "clipboard-list", 10, key: "c"),
    ];

    public override IReadOnlyList<Type> Search => [typeof(OrderSearchSource)];
}
