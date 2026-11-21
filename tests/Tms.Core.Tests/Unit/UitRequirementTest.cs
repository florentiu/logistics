using System.Text.Json;
using Tms.Geo;
using Tms.Labels;
using Tms.Orders;
using Tms.Shared;

namespace Tms.Tests.Unit;

/// <summary>
/// Când se cere cod UIT (RO e-Transport) pentru o partidă: căsuța „UIT necesar” de pe foi (din
/// <c>ETransportTest.php</c>, <c>testDeclarationIsRequiredOnlyAboveTheLimits</c>).
/// </summary>
public sealed class UitRequirementTest
{
    [Fact]
    public void UitIsRequiredOnlyAboveTheLimits()
    {
        static bool Required(params object[] lines) => UitRequirement.IsRequired(NewOrder(lines));

        Assert.False(Required(Line(500, 10000)));              // exact pe prag: nu
        Assert.True(Required(Line(500.01m, 100)));              // peste 500 kg brut
        Assert.True(Required(Line(10, 10000.01m)));             // peste 10.000 lei fără TVA
        Assert.True(Required(Line(300, 100), Line(250, 100))); // se adună liniile partidei
        Assert.False(Required(new Dictionary<string, object> { ["name"] = "Transport", ["qty"] = 1 })); // fără greutate și valoare
    }

    private static Order NewOrder(object[] lines) => new(
        number: "CMD-1",
        receivedAt: new DateTime(2026, 11, 18, 10, 0, 0),
        client: "Client SRL",
        clientCui: "87654321",
        street: "Str. Gării",
        streetNo: "12",
        postalCode: null,
        city: "Brașov",
        county: "BV",
        zone: "transilvania",
        point: new Point(45.6427, 25.5887),
        packages: [new Package(60, 40, 40, 7)],
        lines: DocumentJson.Read<List<OrderLine>>(JsonSerializer.SerializeToElement(lines)));

    private static Dictionary<string, object> Line(decimal grossKg, decimal valueLei) => new()
    {
        ["cn"] = "64041100",
        ["name"] = "Încălțăminte sport",
        ["qty"] = 8,
        ["unit"] = "PR",
        ["netKg"] = Math.Round(grossKg * 0.9m, 2),
        ["grossKg"] = grossKg,
        ["valueLei"] = valueLei,
    };
}
