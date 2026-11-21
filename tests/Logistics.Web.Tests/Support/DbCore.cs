using Logistics.History;
using Logistics.Planning;
using Logistics.Routing;
using Logistics.Settings;
using Logistics.Shipping;
using Logistics.Shipping.Gateway;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using Logistics.Web.Infrastructure;
using Logistics.Web.Modules.Fleet.Infrastructure;
using Logistics.Web.Modules.History.Infrastructure;
using Logistics.Web.Modules.Orders.Infrastructure;
using Logistics.Web.Modules.Planning.Infrastructure;
using Logistics.Web.Modules.Shipping.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Nucleul legat de baza de test, ca în aplicație, cu
/// ceasul oprit la 18.11.2026, 17:00 și drumurile estimate (serverul de rutare nu e pornit).
/// </summary>
public sealed class DbCore(Database database)
{
    public PlanService Service(TimeProvider? clock = null)
    {
        clock ??= TestClock.At(TestData.Now);

        return new PlanService(
            new DbOrderRepository(database, NullLogger<DbOrderRepository>.Instance),
            new DbFleetRepository(database),
            Settings(clock),
            Plans,
            new EstimatedRoads(),
            clock,
            HistoryOn(clock),
            [Shipping(clock)]); // la confirmare: expedierile (ca modulul Expedieri)
    }

    public DbPlanRepository Plans => new(database);

    public TransportLookup Lookup => new(Plans);

    public ShippingService Shipping(TimeProvider clock) =>
        new(new DbShipmentRepository(database), database, HistoryOn(clock), clock, new FixedUser(InMemoryCore.User), new Gateways(), new DbOrderRepository(database, NullLogger<DbOrderRepository>.Instance), Settings(clock));

    private SettingsStore Settings(TimeProvider clock) => new(new DbSettingsRepository(database), clock);

    private HistoryLog HistoryOn(TimeProvider clock) => new(new DbHistoryRepository(database), clock, new FixedUser(InMemoryCore.User));
}
