using Logistics.Domain.Geo;
using Logistics.Infrastructure.Containers.SeaRoutes;

namespace Logistics.Tests.Unit;

/// <summary>
/// Drumurile pe mare ale hărții (rețeaua Eurostat MARNET): trec prin strâmtorile și canalele pe
/// unde merg navele, nu peste uscat, și au longitudini continue.
/// </summary>
public sealed class SeaRoutesTest
{
    private static readonly Point Piraeus = new(37.94, 23.64);
    private static readonly Point Constanta = new(44.17, 28.65);
    private static readonly Point Mundra = new(22.84, 69.73);
    private static readonly Point Shanghai = new(31.23, 121.47);

    private readonly MarnetRoutes routes = new();

    [Fact]
    public void FromPiraeusToConstantaTheRouteGoesThroughTheDardanellesAndTheBosphorus()
    {
        var route = routes.Between(Piraeus, Constanta);

        Assert.Equal((Piraeus, Constanta), (route[0], route[^1]));
        Assert.Contains(route, point => Near(point, new Point(40.2, 26.4), 0.4)); // Dardanele
        Assert.Contains(route, point => Near(point, new Point(41.1, 29.05), 0.3)); // Bosfor
        Assert.InRange(Km(route), 900, 1_400); // ~600 de mile marine
    }

    [Fact]
    public void FromAsiaTheRouteGoesThroughSuezAndAroundSingapore()
    {
        Assert.Contains(routes.Between(Mundra, Piraeus), point => Near(point, new Point(30.6, 32.33), 0.6)); // canalul Suez
        var shanghai = routes.Between(Shanghai, Constanta);
        Assert.Contains(shanghai, point => Near(point, new Point(1.25, 103.8), 1.5)); // strâmtoarea Malacca, la Singapore
        Assert.All(shanghai.Zip(shanghai.Skip(1)), pair => Assert.InRange(Math.Abs(pair.Second.Lng - pair.First.Lng), 0, 180));
    }

    [Fact]
    public void TheSameRouteComesBackTheSame()
    {
        Assert.Equal(routes.Between(Piraeus, Constanta), routes.Between(Piraeus, Constanta));
    }

    private static bool Near(Point point, Point place, double degrees) =>
        Math.Abs(point.Lat - place.Lat) <= degrees && Math.Abs(point.Lng - place.Lng) <= degrees;

    private static double Km(IReadOnlyList<Point> route) =>
        route.Zip(route.Skip(1)).Sum(pair =>
        {
            var dLat = (pair.Second.Lat - pair.First.Lat) * Math.PI / 180;
            var dLng = (pair.Second.Lng - pair.First.Lng) * Math.PI / 180;
            var h = (Math.Sin(dLat / 2) * Math.Sin(dLat / 2)) + (Math.Cos(pair.First.Lat * Math.PI / 180) * Math.Cos(pair.Second.Lat * Math.PI / 180) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2));

            return 2 * 6371 * Math.Asin(Math.Sqrt(h));
        });
}
