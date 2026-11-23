using Logistics.Fleet.Domain;
using Logistics.Orders.Domain;
using Logistics.Planning.Domain;
using Logistics.Planning.Domain.Routing;
using Logistics.Settings.Domain.Transport;
using static Logistics.Tests.Support.TestOrders;

namespace Logistics.Tests.Unit;

/// <summary>Cursa unei mașini: volumul care încape, unde intră o comandă și ordinea opririlor.</summary>
public sealed class RouteTest
{
    [Fact]
    public void EmptyRouteMeansThereAndBack()
    {
        var brasov = Order("A", "Brașov");
        var at = NewRoute().InsertionOf(brasov);

        Assert.Equal(0, at.Position);
        Assert.Equal(2 * DistanceMatrix.EstimateKm(DepotPoint, brasov.Point), at.ExtraKm, 9);
    }

    [Fact]
    public void InsertionAddsExactlyTheKmItPromised()
    {
        var route = NewRoute();
        foreach (var city in (string[])["Brașov", "Constanța"])
        {
            var stop = Stop(Order(city, city));
            route.Insert(stop, route.InsertionOf(stop.Order));
        }

        var ploiesti = Stop(Order("C", "Ploiești")); // pe drumul spre Brașov
        var before = route.Km;
        var at = route.InsertionOf(ploiesti.Order);
        route.Insert(ploiesti, at);

        Assert.True(at.ExtraKm < 5);
        Assert.Equal(before + at.ExtraKm, route.Km, 6);
        Assert.Equal("v1", ploiesti.Result().VehicleId);
    }

    [Fact]
    public void OnlyEightyFivePercentOfTheVolumeIsUsable()
    {
        var route = new Route(new Vehicle("v1", "B 01 TST", "Dubă", 100, 100, 100), DepotPoint, new DistanceMatrix()); // 1 m³

        Assert.True(route.Fits(Order("A", "Brașov", package: new Package(100, 100, 85, 10))));
        Assert.False(route.Fits(Order("B", "Brașov", package: new Package(100, 100, 86, 10))));
    }

    [Fact]
    public void OptimizeRemovesCrossings()
    {
        var route = NewRoute();
        // nord, sud, vest, est, în ordinea asta: drumul se încrucișează
        string[] cities = ["Ploiești", "Giurgiu", "Pitești", "Constanța"];
        for (var i = 0; i < cities.Length; i++)
        {
            route.Insert(Stop(Order(cities[i], cities[i])), new Insertion(0.0, i));
        }
        var before = route.Km;

        route.Optimize();

        Assert.True(route.Km < before);
        Assert.Equal(4, route.Stops.Count);
    }

    private static Route NewRoute() => new(new Vehicle("v1", "B 01 TST", "Dubă", 430, 175, 190), DepotPoint, new DistanceMatrix());

    private static Assignment Stop(Order order) => new(order, 0, false, false, null, Method.Flota, null, "");
}
