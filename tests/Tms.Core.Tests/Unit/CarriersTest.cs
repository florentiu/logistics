using System.Text.Json.Nodes;
using Tms.Planning;
using Tms.Settings;
using Tms.Shared;
using Tms.Tests.Support.InMemory;
using Tms.Transport;

namespace Tms.Tests.Unit;

/// <summary>
/// Transportatorii configurabili: fiecare are coloana lui în plan, prețul lui și zonele lui;
/// cheile rămân aceleași când se schimbă numele, iar un transportator șters nu strică nimic.
/// </summary>
public sealed class CarriersTest
{
    [Fact]
    public async Task ANewCarrierGetsItsOwnColumnPriceAndZones()
    {
        var service = new InMemoryTms().Service();
        var carriers = CompanySettings.DefaultValues()["carriers"]!.AsArray();
        carriers.Add(new JsonObject { ["id"] = "rapid", ["name"] = "Curier Rapid", ["perParcel"] = 11, ["integration"] = "manual", ["color"] = 3 });
        await service.SaveSettingsAsync(WithCarriers(carriers, new JsonObject { ["dobrogea"] = "rapid" }));
        var plan = (await service.PlanAsync()).Plan;

        Assert.Equal(["neplanificat", "flota", "platforma", "curier", "rapid"], plan.ToJson()["totals"]!.AsObject().Select(t => t.Key));
        var dobrogea = plan.Orders.Where(o => o.Order.Zone == "dobrogea" && o.Is(Method.Curierat)).ToList();
        Assert.NotEmpty(dobrogea);
        foreach (var order in dobrogea)
        {
            Assert.Equal("rapid", order.Lane);
            Assert.Equal(11.0 * order.Order.Parcels, order.Cost);
            Assert.EndsWith("→ Curier Rapid", order.Reason, StringComparison.Ordinal);
        }
        Assert.Equal(dobrogea.Count, plan.ToJson()["totals"]!["rapid"]!["count"].ReadInt32());
        Assert.Equal("Curier Rapid", OrderTransport.Filters((await service.SettingsAsync()).Rules.Carriers)["rapid"]);
    }

    [Fact]
    public async Task MovingToACarrierAndWhenTheCarrierIsGone()
    {
        var service = new InMemoryTms().Service();
        var number = (await service.PlanAsync()).Plan.Orders[0].Order.Number;

        Assert.True(await service.IsTargetAsync("curier"));
        Assert.False(await service.IsTargetAsync("nu-exista"));
        await service.MoveAsync([number], MoveTarget.ToCarrier("curier"));
        var moved = (await service.PlanAsync()).Plan.Order(number)!;
        Assert.Equal(("curier", "Mutată manual"), (moved.Lane, moved.Reason));

        // curierul e scos din Setări: comanda mutată la el ajunge în Neplanificate, cu motivul spus
        var zones = new JsonObject(Geo.Locations.Zones.Keys.Select(zone => KeyValuePair.Create(zone, (JsonNode?)"platforma")));
        await service.SaveSettingsAsync(WithCarriers(new JsonArray(CompanySettings.DefaultValues()["carriers"]![0]!.DeepClone()), zones));
        moved = (await service.PlanAsync()).Plan.Order(number)!;
        Assert.Equal((Method.Neplanificat, "Transportatorul ales nu mai e în Setări"), (moved.Method, moved.Reason));
        Assert.Equal(["neplanificat", "flota", "platforma"], (await service.PlanAsync()).Plan.ToJson()["totals"]!.AsObject().Select(t => t.Key));
    }

    [Fact]
    public void TheFormKeepsKeysAndNamesNewOnesAfterTheirName()
    {
        var current = CompanySettings.Defaults();
        var input = current.ToJson();
        input["company"]!["name"] = "Firma";
        var carriers = input["carriers"]!.AsArray();
        carriers.Add(new JsonObject { ["id"] = "nou:1", ["name"] = "Curier Rapid", ["perParcel"] = "9,5", ["integration"] = "manual", ["color"] = 3 });
        carriers.Add(new JsonObject { ["id"] = "nou:2", ["name"] = "Curier Rapid", ["perParcel"] = "9", ["integration"] = "manual" });
        carriers.Add(new JsonObject { ["id"] = "", ["name"] = "Flota", ["perParcel"] = "1", ["integration"] = "manual" });
        carriers[0]!["name"] = "Platforma noastră";   // redenumit: cheia rămâne
        input["smallByZone"]!["banat"] = "nou:1";      // zona trimite deja la cel nou

        var form = SettingsForm.Submit(input, current);
        Assert.Equal([KeyValuePair.Create("carriers.2.perParcel", "Trebuie să fie un număr pozitiv.")], form.Errors); // „9,5”: cu virgulă nu e număr

        carriers[2]!["perParcel"] = "9.5";
        form = SettingsForm.Submit(input, current);
        var settings = form.Settings().ToJson();
        var saved = settings["carriers"]!.AsArray();
        Assert.Empty(form.Errors);
        Assert.Equal(["platforma", "curier", "curier-rapid", "curier-rapid-2", "t-flota"], saved.Select(c => c!["id"].ReadString()));
        Assert.Equal("Platforma noastră", saved[0]!["name"].ReadString());
        Assert.Equal("curier-rapid", settings["smallByZone"]!["banat"].ReadString());
        Assert.Equal([3, 4, 5], saved.Skip(2).Select(c => c!["color"].ReadInt32())); // culoarea aleasă sau una după poziție

        input["carriers"] = new JsonArray();
        Assert.Equal("Adaugă cel puțin un transportator.", SettingsForm.Submit(input, current).Errors["carriers"]);
    }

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

        Assert.Equal((9.5, "manual", 1), (carrier.PerParcel, carrier.Integration, carrier.Color));
        Assert.Equal(new Carrier("rapid", "Curier Rapid", 9.5, options: new Dictionary<string, CarrierOption> { ["location"] = "Depozit" }), carrier);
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

    private static CompanySettings WithCarriers(JsonArray carriers, JsonObject zones) =>
        CompanySettings.FromArray(new JsonObject { ["carriers"] = carriers.DeepClone(), ["smallByZone"] = zones.DeepClone() });
}
