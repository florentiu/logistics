using Microsoft.Extensions.Logging.Abstractions;
using Tms.History;
using Tms.Planning;
using Tms.Routing;
using Tms.Settings;
using Tms.Shipping;
using Tms.Shipping.Gateway;
using Tms.Tests.Support;
using Tms.Tests.Support.InMemory;
using Tms.Web.Infrastructure;
using Tms.Web.Modules.Fleet.Infrastructure;
using Tms.Web.Modules.History.Infrastructure;
using Tms.Web.Modules.Orders.Infrastructure;
using Tms.Web.Modules.Planning.Infrastructure;
using Tms.Web.Modules.Shipping.Infrastructure;

namespace Tms.Web.Tests.Support;

/// <summary>
/// Nucleul legat de baza de test, ca în aplicație, cu
/// ceasul oprit la 18.11.2026, 17:00 și drumurile estimate (serverul de rutare nu e pornit).
/// </summary>
public sealed class DbTms(Database database)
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
        new(new DbShipmentRepository(database), database, HistoryOn(clock), clock, new FixedUser(InMemoryTms.User), new Gateways(), new DbOrderRepository(database, NullLogger<DbOrderRepository>.Instance), Settings(clock));

    private SettingsStore Settings(TimeProvider clock) => new(new DbSettingsRepository(database), clock);

    private HistoryLog HistoryOn(TimeProvider clock) => new(new DbHistoryRepository(database), clock, new FixedUser(InMemoryTms.User));
}
