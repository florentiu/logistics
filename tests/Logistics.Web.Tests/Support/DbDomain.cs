using Logistics.Domain.History;
using Logistics.Domain.Planning;
using Logistics.Domain.Planning.Routing;
using Logistics.Domain.Settings;
using Logistics.Domain.Shipping;
using Logistics.Domain.Shipping.Gateway;
using Logistics.Infrastructure.Data;
using Logistics.Infrastructure.Fleet;
using Logistics.Infrastructure.History;
using Logistics.Infrastructure.Orders;
using Logistics.Infrastructure.Planning;
using Logistics.Infrastructure.Settings;
using Logistics.Infrastructure.Shipping;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Serviciile logicii legate de contextul bazei de test, ca într-o cerere a aplicației, cu
/// ceasul oprit la 18.11.2026, 17:00 și drumurile estimate (serverul de rutare nu e pornit).
/// </summary>
internal sealed class DbDomain(LogisticsDbContext context)
{
    public PlanService Service(TimeProvider? clock = null)
    {
        clock ??= TestClock.At(TestData.Now);

        return new PlanService(
            new DbOrderRepository(context, NullLogger<DbOrderRepository>.Instance),
            new DbFleetRepository(context),
            Settings(),
            Plans,
            new EstimatedRoads(),
            clock,
            HistoryOn(clock),
            [Shipping(clock)]); // la confirmare: expedierile (ca modulul Expedieri)
    }

    public DbPlanRepository Plans => new(context);

    public TransportLookup Lookup => new(Plans);

    public ShippingService Shipping(TimeProvider clock) =>
        new(new DbShipmentRepository(context), new UnitOfWork(context), HistoryOn(clock), clock, new FixedUser(InMemoryDomain.User), new Gateways(), new DbOrderRepository(context, NullLogger<DbOrderRepository>.Instance), Settings());

    private SettingsStore Settings() => new(new DbSettingsRepository(context));

    private HistoryLog HistoryOn(TimeProvider clock) => new(new DbHistoryRepository(context), clock, new FixedUser(InMemoryDomain.User));
}
