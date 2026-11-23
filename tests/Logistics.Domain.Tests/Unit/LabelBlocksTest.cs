using System.Text.Json;
using Logistics.Domain.Fleet;
using Logistics.Domain.Geo;
using Logistics.Domain.Labels;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using static Logistics.Tests.Support.TestOrders;

namespace Logistics.Tests.Unit;

/// <summary>Blocurile foii de colet, fiecare cu regula lui: de unde vin datele și ce se scrie (sau nu) pe foaie.</summary>
public sealed class LabelBlocksTest
{
    [Fact]
    public void RecipientComesFromTheOrderWithTheCountySpelledOut()
    {
        var full = Recipient.Of(OrderTo(street: "Str. Gării", number: "12", cui: "87654321", postal: "500001"));
        var bare = Recipient.Of(OrderTo(street: null, number: null, cui: null, postal: null));

        Assert.Equal(("Str. Gării 12", "Brașov", "Brașov", "87654321", "500001"), (full.Street, full.City, full.County, full.Cui, full.Postal));
        Assert.Equal(("", (string?)null, (string?)null), (bare.Street, bare.Cui, bare.Postal)); // fără spații rămase, fără „null”
    }

    [Fact]
    public void SenderIsTheCompanyLeavingFromTheDepot()
    {
        var full = Sender.Of(TestData.Company(), Depot.Locate("Cluj-Napoca"));
        var bare = Sender.Of(new Company(Name: "Firma"), Depot.Locate("București"));

        Assert.Equal(("Firma Test SRL", "12345678", "Str. Depozitului 7", "Cluj-Napoca", "Cluj"), (full.Name, full.Cui, full.Street, full.City, full.County));
        Assert.Equal(((string?)null, ""), (bare.Cui, bare.Street)); // CUI gol nu apare pe foaie
    }

    [Fact]
    public void ContentHasTheBoxButNotYetTheProduct()
    {
        var content = Content.Of(new Package(60, 40, 35, 9));

        Assert.Equal(("", (decimal?)null, "", "60 × 40 × 35 cm", (decimal?)9), (content.Name, content.Qty, content.Unit, content.Dims, content.Kg));
        Assert.Equal(JsonValueKind.Number, content.ToJson()["kg"]!.GetValueKind());
    }

    [Fact]
    public void UitIsAskedOnlyOnTheFleetAndOverTheLimit()
    {
        var heavy = OrderTo(grossKg: 600);
        var light = OrderTo(grossKg: 40);
        var fleet = new LabelTransport(OrderTransport.By(Method.Flota, ""));

        Assert.True(fleet.Block(heavy).UitRequired);
        Assert.False(fleet.Block(light).UitRequired);
        Assert.False(new LabelTransport(OrderTransport.ByCarrier(new Carrier("curier", "Curier", 16), "")).Block(heavy).UitRequired); // curierul are AWB
    }

    [Fact]
    public void OnATripTheBlockHasTheVanAndTheStop()
    {
        var stops = new List<PlannedOrder>();
        string[] cities = ["Ploiești", "Brașov"];
        for (var i = 0; i < cities.Length; i++)
        {
            var assignment = new Assignment(Order($"S{i}", cities[i]), 0, false, false, null, Method.Flota, null, "");
            assignment.StopAt(i + 1, "");
            stops.Add(assignment.Result());
        }
        var trip = new Trip(new Vehicle("v1", "B 01 TST", "Dubă", 430, 175, 190), stops, "Brașov", 0.2, 14.3, 340, 300, 850, false, false);
        var block = LabelTransport.OnTrip(trip, stops[1]).Block(stops[1].Order);

        Assert.Equal(("Mașina proprie", "B 01 TST", "Brașov", (int?)2, (int?)2), (block.Label, block.Plate, block.Destination, block.Stop, block.Stops));
        Assert.Equal((true, false), (block.IsFleet, block.IsCourier));
    }

    [Fact]
    public void FactoryMakesOneSheetPerParcelEachWithItsOwnCode()
    {
        var sheets = new LabelFactory(InMemoryDomain.Urls).ForOrder(
            Order("A", "Brașov", boxes: 3),
            new LabelTransport(OrderTransport.ByCarrier(new Carrier("curier", "Curier", 16), "")),
            Sender.Of(TestData.Company(), Depot.Locate("București")),
            new DateOnly(2026, 11, 19));

        Assert.Equal(["A-01", "A-02", "A-03"], sheets.Select(s => s.Code));
        Assert.Equal([(1, 3), (2, 3), (3, 3)], sheets.Select(s => (s.N, s.Total)));
        Assert.Equal("http://example.com/labels/parcel/A/2", sheets[1].Link);
        Assert.Equal(3, sheets.Select(s => s.Qr).Distinct().Count()); // câte un cod QR pe colet
        Assert.StartsWith("<svg", sheets[0].Qr, StringComparison.Ordinal);
    }

    private static Order OrderTo(string? street = "Str. Gării", string? number = "12", string? cui = "87654321", string? postal = null, double grossKg = 10) => new(
        number: "CMD-1",
        receivedAt: new DateTime(2026, 11, 18, 10, 0, 0),
        client: "Client SRL",
        clientCui: cui,
        street: street,
        streetNo: number,
        postalCode: postal,
        city: "Brașov",
        county: "BV",
        zone: "transilvania",
        point: new Point(45.6427, 25.5887),
        packages: [new Package(60, 40, 40, 7)],
        lines: DocumentJson.Read<List<OrderLine>>(JsonSerializer.SerializeToElement(new[]
        {
            new { cn = "64041100", name = "Încălțăminte", qty = 8, unit = "PR", netKg = grossKg * 0.9, grossKg, valueLei = 900 },
        })));
}
