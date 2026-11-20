using System.Text.Json.Nodes;
using Tms.Transport;

namespace Tms.Tests.Unit;

/// <summary>
/// Transportatorii configurabili: fiecare are coloana lui în plan, prețul lui și zonele lui;
/// cheile rămân aceleași când se schimbă numele, iar un transportator șters nu strică nimic.
/// </summary>
public sealed class CarriersTest
{
    [Theory]
    [InlineData("platforma")]
    [InlineData("curier-rapid")]
    [InlineData("dhl2")]
    public void CarrierKeysCanBeLowercaseWordsAndDigits(string id) => Assert.True(Carrier.IsValidId(id));

    [Theory]
    [InlineData("")]
    [InlineData("flota")]
    [InlineData("neplanificat")]
    [InlineData("curierat")]
    [InlineData("vehicle:v1")]
    [InlineData("Cu Spațiu")]
    [InlineData("nou:1")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 31
    public void CarrierKeysCannotLookLikeAMethodOrAVan(string id) => Assert.False(Carrier.IsValidId(id));

    [Fact]
    public void SavedCarriersAreReadBackAsTheyWereWritten()
    {
        var saved = JsonNode.Parse("""
            [
                {"id": "platforma", "name": "Platformă curierat", "perParcel": 18, "integration": "manual", "color": 1},
                {"id": "rapid", "name": "Curier Rapid", "perParcel": 9.5, "integration": "innoship", "color": 3,
                 "options": {"location": "Depozit", "courierId": 7, "serviceId": 1}}
            ]
            """)!.AsArray();

        var carriers = Carriers.FromArray(saved);

        Assert.True(JsonNode.DeepEquals(saved, carriers.ToJson()), carriers.ToJson().ToJsonString());
        Assert.Equal(["neplanificat", "flota", "platforma", "rapid"], carriers.Lanes);
        Assert.Equal(7, carriers.Get("rapid").Options["courierId"].ToInt32());
        Assert.Equal("Depozit", carriers.Get("rapid").Options["location"].ToString());
    }

    [Fact]
    public void WhatCannotBeReadTakesTheDefault()
    {
        var carrier = Carrier.FromArray(new JsonObject
        {
            ["id"] = "rapid",
            ["name"] = "Curier Rapid",
            ["perParcel"] = "9.5",          // din formular, ca text
            ["integration"] = "necunoscută", // nu mai există: de mână
            ["color"] = 9,                   // în afara temei: prima culoare
            ["options"] = new JsonObject { ["courierId"] = 1.5, ["list"] = new JsonArray(), ["location"] = "Depozit" },
        });

        Assert.Equal((9.5m, "manual", 1), (carrier.PerParcel, carrier.Integration, carrier.Color));
        Assert.Equal(new Carrier("rapid", "Curier Rapid", 9.5m, options: new Dictionary<string, CarrierOption> { ["location"] = "Depozit" }), carrier);
    }

    [Fact]
    public void ADeletedCarrierIsShownByItsKey()
    {
        var carriers = Carriers.FromArray([new JsonObject { ["id"] = "platforma", ["name"] = "Platformă", ["perParcel"] = 18 }]);

        Assert.Equal("curier", carriers.Get("curier").Name);
        Assert.Equal(OrderTransport.ByCarrier(Carrier.Unknown("curier"), "Motiv"), carriers.Transport("curier", "Motiv"));
        Assert.Equal(Method.Flota, carriers.Transport("flota", "Motiv").Method);
        Assert.Throws<ArgumentException>(() => new Carriers([]));
    }
}
