using System.Text.Json;
using Logistics.Planning;
using Logistics.Settings;
using Logistics.Tests.Support.InMemory;
using Logistics.Transport;

namespace Logistics.Tests.Unit;

/// <summary>
/// Transportatorii configurabili: fiecare are coloana lui în plan, prețul lui și zonele lui;
/// cheile rămân aceleași când se schimbă numele, iar un transportator șters nu strică nimic.
/// </summary>
public sealed class CarriersTest
{
    private static readonly SettingsDocument Defaults = new();

    [Fact]
    public async Task ANewCarrierGetsItsOwnColumnPriceAndZones()
    {
        var service = new InMemoryCore().Service();
        await service.SaveSettingsAsync(CompanySettings.From(Defaults with
        {
            Carriers = [.. Defaults.Carriers, new CarrierDocument { Id = "rapid", Name = "Curier Rapid", PerParcel = 11, Color = 3 }],
            SmallByZone = Zones(("dobrogea", "rapid")),
        }));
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
        Assert.Equal(dobrogea.Count, plan.ToJson()["totals"]!["rapid"]!["count"]!.GetValue<int>());
        Assert.Equal("Curier Rapid", OrderTransport.Filters((await service.SettingsAsync()).Rules.Carriers)["rapid"]);
    }

    [Fact]
    public async Task MovingToACarrierAndWhenTheCarrierIsGone()
    {
        var service = new InMemoryCore().Service();
        var number = (await service.PlanAsync()).Plan.Orders[0].Order.Number;

        Assert.True(await service.IsTargetAsync("curier"));
        Assert.False(await service.IsTargetAsync("nu-exista"));
        await service.MoveAsync([number], MoveTarget.ToCarrier("curier"));
        var moved = (await service.PlanAsync()).Plan.Order(number)!;
        Assert.Equal(("curier", "Mutată manual"), (moved.Lane, moved.Reason));

        // curierul e scos din Setări: comanda mutată la el ajunge în Neplanificate, cu motivul spus
        await service.SaveSettingsAsync(CompanySettings.From(Defaults with
        {
            Carriers = [Defaults.Carriers[0]],
            SmallByZone = Geo.Locations.Zones.Keys.ToDictionary(zone => zone, _ => "platforma"),
        }));
        moved = (await service.PlanAsync()).Plan.Order(number)!;
        Assert.Equal((Method.Neplanificat, "Transportatorul ales nu mai e în Setări"), (moved.Method, moved.Reason));
        Assert.Equal(["neplanificat", "flota", "platforma"], (await service.PlanAsync()).Plan.ToJson()["totals"]!.AsObject().Select(t => t.Key));
    }

    [Fact]
    public void TheSubmissionKeepsKeysAndNamesNewOnesAfterTheirName()
    {
        var current = CompanySettings.Defaults();
        var sent = current.ToDocument() with
        {
            Company = new Company(Name: "Firma"),
            Carriers =
            [
                current.ToDocument().Carriers[0] with { Name = "Platforma noastră" }, // redenumit: cheia rămâne
                current.ToDocument().Carriers[1],
                new CarrierDocument { Id = "nou:1", Name = "Curier Rapid", PerParcel = 9.5, Color = 3 },
                new CarrierDocument { Id = "nou:2", Name = "Curier Rapid", PerParcel = 9 },
                new CarrierDocument { Id = "", Name = "Flota", PerParcel = 1 },
            ],
            SmallByZone = Zones(("banat", "nou:1")), // zona trimite deja la cel nou
        };

        var (prepared, _) = SettingsSubmission.Prepare(sent, current);

        Assert.Empty(new SettingsValidator().Validate(prepared).Errors);
        Assert.Equal(["platforma", "curier", "curier-rapid", "curier-rapid-2", "t-flota"], prepared.Carriers.Select(c => c.Id));
        Assert.Equal("Platforma noastră", prepared.Carriers[0].Name);
        Assert.Equal("curier-rapid", prepared.SmallByZone["banat"]);
        Assert.Equal([3, 4, 5], prepared.Carriers.Skip(2).Select(c => c.Color)); // culoarea aleasă sau una după poziție

        var none = SettingsSubmission.Prepare(sent with { Carriers = [] }, current).Settings;
        Assert.Equal("Adaugă cel puțin un transportator.", new SettingsValidator().Validate(none).Errors.First(e => e.PropertyName == "Carriers").ErrorMessage);
    }

    [Fact]
    public void AnInnoshipCarrierNeedsItsLocationAndTheApiKeyIsNeverKept()
    {
        var current = CompanySettings.Defaults();
        var sent = current.ToDocument() with
        {
            Company = new Company(Name: "Firma"),
            Carriers = [new CarrierDocument { Id = "platforma", Name = "Platformă", PerParcel = 18, Integration = Carrier.InnoshipIntegration, ApiKey = " cheie " }],
            SmallByZone = Geo.Locations.Zones.Keys.ToDictionary(zone => zone, _ => "platforma"),
        };

        var (prepared, keys) = SettingsSubmission.Prepare(sent, current);

        Assert.Equal(["cheie"], keys);
        Assert.Null(prepared.Carriers[0].ApiKey);
        Assert.Equal("Completează locația din contul Innoship.", new SettingsValidator().Validate(prepared).Errors.Single().ErrorMessage);
        Assert.Equal("Carriers[0].Options.Location", new SettingsValidator().Validate(prepared).Errors.Single().PropertyName);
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
        const string saved = """
            [
                {"id": "platforma", "name": "Platformă curierat", "perParcel": 18, "integration": "manual", "color": 1},
                {"id": "rapid", "name": "Curier Rapid", "perParcel": 9.5, "integration": "innoship", "color": 3,
                 "options": {"location": "Depozit", "courierId": 7, "serviceId": 1}}
            ]
            """;

        var documents = JsonSerializer.Deserialize<List<CarrierDocument>>(saved, SettingsDocument.Json)!;
        var carriers = new Carriers(documents.Select(c => c.ToCarrier()));

        Assert.Equal(documents, carriers.All.Select(CarrierDocument.From));
        Assert.Equal(["neplanificat", "flota", "platforma", "rapid"], carriers.Lanes);
        Assert.Equal(new InnoshipOptions("Depozit", 7, 1), carriers.Get("rapid").Innoship);
        Assert.Null(carriers.Get("platforma").Innoship);
    }

    [Fact]
    public void ADeletedCarrierIsShownByItsKey()
    {
        var carriers = new Carriers([new Carrier("platforma", "Platformă", 18)]);

        Assert.Equal("curier", carriers.Get("curier").Name);
        Assert.Equal(OrderTransport.ByCarrier(Carrier.Unknown("curier"), "Motiv"), carriers.Transport("curier", "Motiv"));
        Assert.Equal(Method.Flota, carriers.Transport("flota", "Motiv").Method);
        Assert.Throws<ArgumentException>(() => new Carriers([]));
    }

    /// <summary>Zonele implicite, cu câteva schimbate.</summary>
    private static Dictionary<string, string> Zones(params (string Zone, string Carrier)[] changes)
    {
        var zones = new Dictionary<string, string>(Defaults.SmallByZone);
        foreach (var (zone, carrier) in changes)
        {
            zones[zone] = carrier;
        }

        return zones;
    }
}
