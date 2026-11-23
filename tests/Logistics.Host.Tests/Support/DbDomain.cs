using Logistics.Fleet.Infrastructure;
using Logistics.History.Domain;
using Logistics.History.Infrastructure;
using Logistics.Orders.Infrastructure;
using Logistics.Planning.Domain;
using Logistics.Planning.Domain.Routing;
using Logistics.Planning.Infrastructure;
using Logistics.Platform.Data;
using Logistics.Settings.Domain;
using Logistics.Settings.Infrastructure;
using Logistics.Shipping.Domain;
using Logistics.Shipping.Domain.Gateway;
using Logistics.Shipping.Infrastructure;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Logistics.Host.Tests.Support;

/// <summary>
/// Serviciile modulelor legate de baza de test, ca în aplicație, cu
/// ceasul oprit la 18.11.2026, 17:00 și drumurile estimate (serverul de rutare nu e pornit).
/// </summary>
public sealed class DbDomain(Database database)
{
    public PlanService Service(TimeProvider? clock = null)
    {
        clock ??= TestClock.At(TestData.Now);

        return new PlanService(
            new DbOrderRepository(database, NullLogger<DbOrderRepository>.Instance),
            new DbFleetRepository(database),
            Settings(),
            Plans,
            new EstimatedRoads(),
            clock,
            HistoryOn(clock),
            [Shipping(clock)]); // la confirmare: expedierile (ca modulul Expedieri)
    }

    public DbPlanRepository Plans => new(database);

    public TransportLookup Lookup => new(Plans);

    public ShippingService Shipping(TimeProvider clock) =>
        new(new DbShipmentRepository(database), database, HistoryOn(clock), clock, new FixedUser(InMemoryDomain.User), new Gateways(), new DbOrderRepository(database, NullLogger<DbOrderRepository>.Instance), Settings());

    private SettingsStore Settings() => new(new DbSettingsRepository(database));

    private HistoryLog HistoryOn(TimeProvider clock) => new(new DbHistoryRepository(database), clock, new FixedUser(InMemoryDomain.User));
}
