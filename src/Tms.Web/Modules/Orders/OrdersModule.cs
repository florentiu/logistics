using Tms.Orders;
using Tms.Web.Modules.Orders.Infrastructure;

namespace Tms.Web.Modules.Orders;

/// <summary>Comenzi: comenzile primite (tabelul cu filtre), API-ul lor și căutarea după număr. Nucleul: Tms.Orders.</summary>
public sealed class OrdersModule : Module
{
    public override string Id => "orders";

    public override string Title => "Comenzi";

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<IOrderRepository, DbOrderRepository>();
        services.AddSingleton<OrderSearch>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "orders", "Comenzi", "clipboard-list", 10, key: "c"),
    ];

    public override IReadOnlyList<Type> Search => [typeof(OrderSearchSource)];
}
