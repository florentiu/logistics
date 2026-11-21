using Logistics.Fleet;
using Logistics.Orders;
using Logistics.Planning;
using Logistics.Routing;
using Logistics.Settings;
using Logistics.Shared;
using Logistics.Transport;
using static Logistics.Tests.Support.TestOrders;

namespace Logistics.Tests.Unit;

/// <summary>
/// Regulile planificării, câte una pe test: depozitul în București, dube de 4,3 × 1,75 × 1,9 m,
/// setările implicite, distanțe estimate.
/// </summary>
public sealed class PlannerTest
{
    [Fact]
    public void BigOrderGoesWithTheFleetToTheEndOfATrip()
    {
        var plan = Plan([Order("MARE", "Brașov", boxes: 8)]);
        var order = plan.Order("MARE")!;

        Assert.Equal((Method.Flota, "v1", (int?)1), (order.Method, order.VehicleId, order.Stop));
        Assert.StartsWith("Comandă mare · capătul cursei", order.Reason, StringComparison.Ordinal);
        Assert.Equal("Brașov", plan.Trip("v1")!.Destination);
        Assert.True(plan.Trip("v2")!.IsEmpty);
    }

    [Fact]
    public void SmallOrderOnTheWayRidesWithTheVan()
    {
        var plan = Plan([Order("MARE", "Brașov", boxes: 8), Order("MICA", "Ploiești")]);
        var small = plan.Order("MICA")!;

        Assert.Equal((Method.Flota, "v1", true), (small.Method, small.VehicleId, small.OnTheWay));
        Assert.StartsWith("Pe drumul spre Brașov · ocol", small.Reason, StringComparison.Ordinal);
        Assert.Equal([small], plan.OnTheWay());
        Assert.Equal(18.0, plan.SavedOnTheWay); // Muntenia → platforma, 18 lei pe colet
    }

    [Fact]
    public void SmallOrderOffTheWayGoesWithTheZoneCourier()
    {
        var small = Plan([Order("MARE", "Brașov", boxes: 8), Order("MICA", "Constanța", boxes: 2)]).Order("MICA")!;

        Assert.Equal(("curier", false, 32.0), (small.Lane, small.OnTheWay, small.Cost)); // 16 lei × 2 colete
        Assert.Equal("Comandă mică, nu e pe drumul mașinii · Dobrogea → Curier", small.Reason);
    }

    [Fact]
    public void DetourLimitDecidesWhoTakesASmallOrder()
    {
        Order[] orders = [Order("MARE", "Brașov", boxes: 8), Order("MICA", "Pitești")];
        var detour = Plan(orders, settings: new SettingsDocument { MaxDetourKm = 1000 }).Order("MICA")!.Detour!.Value;
        Assert.True(detour > 15); // cu limita implicită (15 km) Piteștiul nu e pe drum

        Assert.Equal(Method.Flota, Plan(orders, settings: new SettingsDocument { MaxDetourKm = detour + 1 }).Order("MICA")!.Method);
        Assert.Equal("platforma", Plan(orders, settings: new SettingsDocument { MaxDetourKm = detour - 1 }).Order("MICA")!.Lane);
    }

    [Fact]
    public void BigOrderTakesAStartedTripBeforeANewVan()
    {
        // Pe drum, ocolul prin cursa spre Brașov (Otopeni → Brașov e lungit aici, ca pe un drum
        // ocolit) trece de drumul dus-întors până la Otopeni, dar e în limita din Setări (60 km):
        // comanda urcă pe cursa pornită, nu pornește a doua dubă.
        var (depot, otopeni, brasov) = (DepotPoint, Order("APROAPE", "Otopeni", boxes: 8), Order("MARE", "Brașov", boxes: 8));
        var roundTrip = 2 * DistanceMatrix.EstimateKm(depot, otopeni.Point);
        var detour = roundTrip + 9;
        var otopeniToBrasov = detour + DistanceMatrix.EstimateKm(depot, brasov.Point) - DistanceMatrix.EstimateKm(depot, otopeni.Point);
        var roads = new RoadMatrix();
        roads.Set(otopeni.Point.Key, brasov.Point.Key, otopeniToBrasov, 120);
        roads.Set(brasov.Point.Key, otopeni.Point.Key, otopeniToBrasov, 120);
        Order[] orders = [brasov, otopeni];

        var near = Plan(orders, roads: roads).Order("APROAPE")!;
        Assert.True(detour <= 60);
        Assert.Equal((Method.Flota, "v1"), (near.Method, near.VehicleId));

        // peste limită, pornește a doua dubă
        var limited = Plan(orders, settings: new SettingsDocument { MaxDetourBigKm = detour - 1 }, roads: roads).Order("APROAPE")!;
        Assert.Equal((Method.Flota, "v2"), (limited.Method, limited.VehicleId));
    }

    [Fact]
    public void BigOrderTooFarForOneDayStaysUnplanned()
    {
        var order = Plan([Order("MARE", "Timișoara", boxes: 8)]).Order("MARE")!;

        Assert.Equal((Method.Neplanificat, (string?)null), (order.Method, order.VehicleId));
        Assert.Matches("^Comandă mare la [0-9]+ km: dus-întors trece de 800 km pe zi$", order.Reason);
    }

    [Fact]
    public void BigOrdersThatNoLongerFitStayUnplanned()
    {
        // o dubă ia cel mult ~12,15 m³ (85%); fiecare comandă are 20 de cutii (1,92 m³)
        var plan = Plan([.. Enumerable.Range(1, 7).Select(i => Order($"MARE{i}", "Brașov", boxes: 20))], vans: 1);

        Assert.Equal(6, plan.Trip("v1")!.Stops.Count);
        Assert.Equal(["MARE7"], plan.Numbers(Method.Neplanificat));
        Assert.Equal("Comandă mare: nu mai e loc în mașinile flotei", plan.Order("MARE7")!.Reason);
    }

    [Fact]
    public void DispatcherCanPutAnOrderOnAChosenVan()
    {
        var plan = Plan([Order("MARE", "Brașov", boxes: 8), Order("MICA", "Constanța")], moves: new() { ["MICA"] = "vehicle:v2" });
        var small = plan.Order("MICA")!;

        Assert.Equal((Method.Flota, "v2", true, "Mutată manual"), (small.Method, small.VehicleId, small.Manual, small.Reason));
    }

    [Fact]
    public void DispatcherMoveWinsOverTheRules()
    {
        var big = Plan([Order("MARE", "Brașov", boxes: 8)], moves: new() { ["MARE"] = "curier" }).Order("MARE")!;

        Assert.Equal(("curier", (string?)null, 128.0), (big.Lane, big.VehicleId, big.Cost)); // 16 lei × 8 colete
    }

    [Fact]
    public void MoveToAVanThatNoLongerExistsStillGoesWithTheFleet()
    {
        var small = Plan([Order("MARE", "Brașov", boxes: 8), Order("MICA", "Ploiești")], moves: new() { ["MICA"] = "vehicle:v9" }).Order("MICA")!;

        Assert.Equal((Method.Flota, (string?)null, "v1"), (small.Method, small.PinnedVehicle, small.VehicleId));
    }

    [Fact]
    public void OverloadedVanIsReported()
    {
        // dispecerul pune pe o dubă mai mult decât încape: planul spune, nu ascunde
        Order[] orders = [.. Enumerable.Range(1, 7).Select(i => Order($"MARE{i}", "Brașov", boxes: 20))];
        var plan = Plan(orders, moves: orders.ToDictionary(o => o.Number, _ => "vehicle:v1"), vans: 1);

        Assert.Equal([plan.Trip("v1")!], plan.OverloadedTrips());
        Assert.Empty(plan.OrdersWith(Method.Neplanificat));
    }

    /// <param name="orders">Comenzile.</param>
    /// <param name="moves">Nr. comandă → destinație, ca în API („vehicle:v2”, „curier”).</param>
    /// <param name="settings">Setările schimbate față de cele implicite.</param>
    /// <param name="vans">Câte dube are flota.</param>
    /// <param name="roads">Distanțele „reale”, unde testul le vrea altfel decât estimate.</param>
    private static Plan Plan(IReadOnlyList<Order> orders, Dictionary<string, string>? moves = null, SettingsDocument? settings = null, int vans = 2, RoadMatrix? roads = null)
    {
        var fleet = Enumerable.Range(1, vans).Select(i => new Vehicle($"v{i}", $"B 0{i} TST", "Dubă", 430, 175, 190)).ToList();
        var planner = new Planner(CompanySettings.From(settings ?? new SettingsDocument()).Rules, fleet, Logistics.Settings.Depot.Locate("București"), new DistanceMatrix(roads));
        var targets = (moves ?? []).Select(m => (m.Key, Target: MoveTarget.Parse(m.Value))).Where(m => m.Target is not null).ToDictionary(m => m.Key, m => m.Target!);

        return planner.Compute(orders, targets, RomanianClock.At(new DateTime(2026, 11, 18, 17, 0, 0)));
    }
}
