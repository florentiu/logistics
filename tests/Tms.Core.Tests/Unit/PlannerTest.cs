using System.Text.Json.Nodes;
using Tms.Fleet;
using Tms.Orders;
using Tms.Planning;
using Tms.Routing;
using Tms.Settings;
using Tms.Shared;
using Tms.Transport;
using static Tms.Tests.Support.TestOrders;

namespace Tms.Tests.Unit;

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
        var detour = Plan(orders, settings: new JsonObject { ["maxDetourKm"] = 1000 }).Order("MICA")!.Detour!.Value;
        Assert.True(detour > 15); // cu limita implicită (15 km) Piteștiul nu e pe drum

        Assert.Equal(Method.Flota, Plan(orders, settings: new JsonObject { ["maxDetourKm"] = detour + 1 }).Order("MICA")!.Method);
        Assert.Equal("platforma", Plan(orders, settings: new JsonObject { ["maxDetourKm"] = detour - 1 }).Order("MICA")!.Lane);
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
    private static Plan Plan(IReadOnlyList<Order> orders, Dictionary<string, string>? moves = null, JsonObject? settings = null, int vans = 2)
    {
        var fleet = Enumerable.Range(1, vans).Select(i => new Vehicle($"v{i}", $"B 0{i} TST", "Dubă", 430, 175, 190)).ToList();
        var planner = new Planner(CompanySettings.FromArray(settings ?? []).Rules, fleet, Tms.Settings.Depot.Locate("București"), new DistanceMatrix());
        var targets = (moves ?? []).Select(m => (m.Key, Target: MoveTarget.Parse(m.Value))).Where(m => m.Target is not null).ToDictionary(m => m.Key, m => m.Target!);

        return planner.Compute(orders, targets, RomanianClock.At(new DateTime(2026, 11, 18, 17, 0, 0)));
    }
}
