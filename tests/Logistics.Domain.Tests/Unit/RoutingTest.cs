using System.Text.Json.Nodes;
using Logistics.Domain.Geo;
using Logistics.Domain.Planning.Routing;
using Logistics.Infrastructure.Routing;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Distanțele: estimate fără server (pe linie dreaptă, cu factorul de drum), iar cu server, aflate
/// o dată și păstrate.
/// </summary>
public sealed class RoutingTest
{
    private static readonly Point Bucuresti = new(44.4268, 26.1025);
    private static readonly Point Brasov = new(45.6427, 25.5887);
    private static readonly Point Ploiesti = new(44.9419, 26.0225);

    [Fact]
    public void WithoutAServerDistancesAreEstimated()
    {
        var distances = new DistanceMatrix();

        Assert.False(distances.IsReal);
        Assert.Equal(169.32062333606837, DistanceMatrix.EstimateKm(Bucuresti, Brasov), 10);
        Assert.Equal(156.29596000252465, distances.Minutes(Bucuresti, Brasov), 10);
        Assert.Equal(340.4617944512016, distances.RoundTripKm(Bucuresti, [Brasov, Ploiesti]), 10);
        Assert.Equal(0, distances.RoundTripKm(Bucuresti, []));
        Assert.Equal(0, distances.Km(Bucuresti, new Point(44.426801, 26.102501))); // același punct (~1 m)
    }

    [Fact]
    public async Task DistancesFromTheServerAreAskedOnceAndKept()
    {
        var http = new FakeHttp().On("GET", "/table/v1/driving/26.10250,44.42680;25.58870,45.64270", 200, JsonNode.Parse("""
            {"code": "Ok", "distances": [[0, 170500], [171200, 0]], "durations": [[0, 9000], [9060, 0]]}
            """));
        var routing = Routing(http, new InMemoryRoadCache());

        var matrix = await routing.MatrixAsync([Bucuresti, Brasov]);
        await routing.MatrixAsync([Brasov, Bucuresti]);

        Assert.Equal((170.5, 150.0), (matrix!.Km(Bucuresti.Key, Brasov.Key), matrix.Minutes(Bucuresti.Key, Brasov.Key)));
        Assert.Equal((171.2, 151.0), (matrix.Km(Brasov.Key, Bucuresti.Key), matrix.Minutes(Brasov.Key, Bucuresti.Key)));
        Assert.Single(http.Requests); // a doua oară, din cache
    }

    [Fact]
    public async Task WhatTheServerDoesNotKnowIsEstimated()
    {
        var http = new FakeHttp().On("GET", "/table/", 200, JsonNode.Parse("""
            {"code": "Ok", "distances": [[0, 170500], [171200, 0]], "durations": [[0, 9000], [null, 0]]}
            """));

        var distances = new DistanceMatrix(await Routing(http, new InMemoryRoadCache()).MatrixAsync([Bucuresti, Brasov]));

        Assert.True(distances.IsReal);
        Assert.Equal(170.5, distances.Km(Bucuresti, Brasov));
        Assert.Equal(DistanceMatrix.EstimateKm(Brasov, Bucuresti), distances.Km(Brasov, Bucuresti));
    }

    [Fact]
    public async Task ARouteIsRoundedSimplifiedAndKept()
    {
        var http = new FakeHttp().On("GET", "/route/v1/driving/", 200, JsonNode.Parse("""
            {"code": "Ok", "routes": [{"distance": 171456, "duration": 9629.5,
             "geometry": {"coordinates": [[26.102504, 44.426801], [25.8456, 45.034755], [25.588704, 45.642705]]}}]}
            """));
        var cache = new InMemoryRoadCache();
        var routing = Routing(http, cache);

        var route = await routing.RouteAsync([Bucuresti, Brasov]);

        Assert.Equal((171.5, 160.0), (route!.Km, route.Minutes));
        Assert.Equal([new Point(44.4268, 26.1025), new Point(45.64271, 25.5887)], route.Coords); // punctul de pe linie a ieșit
        Assert.Same(route, await routing.RouteAsync([Bucuresti, Brasov]));
        Assert.Equal(
            "http://osrm.test/route/v1/driving/26.10250,44.42680;25.58870,45.64270?overview=full&geometries=geojson",
            Assert.Single(http.Requests).Url);
    }

    [Fact]
    public async Task WhenTheServerDoesNotAnswerThereIsNothing()
    {
        var routing = Routing(new FakeHttp().On("GET", "/route/", 200, JsonNode.Parse("""{"code": "NoRoute"}""")), new InMemoryRoadCache());

        Assert.Null(await routing.MatrixAsync([Bucuresti, Brasov]));
        Assert.Null(await routing.RouteAsync([Bucuresti, Brasov]));
        Assert.Null(await new EstimatedRoads().MatrixAsync([Bucuresti, Brasov]));
    }

    private static OsrmRoads Routing(FakeHttp http, InMemoryRoadCache cache) =>
        new(new Uri("http://osrm.test/"), http, cache, TestClock.At(new DateTime(2026, 11, 18, 10, 0, 0)));
}
