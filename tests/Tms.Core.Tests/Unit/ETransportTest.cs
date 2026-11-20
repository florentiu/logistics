using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;
using Tms.ETransport;
using Tms.Fleet;
using Tms.Geo;
using Tms.Orders;
using Tms.Settings;
using Tms.Shared;
using Tms.Tests.Support;

namespace Tms.Tests.Unit;

/// <summary>
/// Regulile RO e-Transport, câte una pe test: când se declară o partidă, ce lipsește, și cum
/// arată declarația (pe schema oficială ANAF).
/// </summary>
public sealed class ETransportTest
{
    private static readonly DateOnly Day = new(2026, 11, 19);

    [Fact]
    public void DeclarationIsRequiredOnlyAboveTheLimits()
    {
        static bool Required(params object[] lines) => Declarations.IsRequired(NewOrder(lines));

        Assert.False(Required(Line(500, 10000)));              // exact pe prag: nu
        Assert.True(Required(Line(500.01, 100)));              // peste 500 kg brut
        Assert.True(Required(Line(10, 10000.01)));             // peste 10.000 lei fără TVA
        Assert.True(Required(Line(300, 100), Line(250, 100))); // se adună liniile partidei
    }

    [Fact]
    public void SummarySaysWhatTheConsignmentIsMissing()
    {
        var empty = Declarations.Summary(NewOrder([], cui: null, street: null), stop: 2);
        Assert.Equal(["liniile de marfă", "CUI-ul clientului", "strada de livrare"], empty.Missing);
        Assert.Equal(((int?)2, 0, 0.0, false), (empty.Stop, empty.Lines, empty.GrossKg, empty.Required));

        var full = Declarations.Summary(NewOrder([Line(600.456, 12000)]));
        Assert.Empty(full.Missing);
        Assert.Equal("Str. Gării 12, Brașov, BV", full.Address);
        Assert.Equal((600.46, 12000.0, true), (full.GrossKg, full.ValueLei, full.Required));
    }

    [Fact]
    public void CompanyNeedsNameCuiAndStreetToDeclare()
    {
        static IReadOnlyList<string> Missing(Company company) => new Declarations(company, Depot.Locate("București")).MissingCompanyData();

        Assert.Equal(["denumirea firmei", "CUI-ul firmei", "strada depozitului"], Missing(new Company()));
        Assert.Equal(["CUI-ul firmei"], Missing(new Company(Name: "Firma", Cui: "RO123", Street: "Str. A")));
        Assert.Empty(Missing(TestData.Company()));
    }

    [Theory]
    [InlineData("B 01 TMS", "B01TMS")]
    [InlineData("b-01-tms", "B01TMS")]
    [InlineData("CJ 123 ABC", "CJ123ABC")]
    public void PlateKeepsOnlyLettersAndDigits(string plate, string code) => Assert.Equal(code, Declarations.Plate(plate));

    [Fact]
    public void DeclarationFollowsTheAnafSchema()
    {
        var xml = new Declarations(TestData.Company(), Depot.Locate("București")).Xml(NewOrder([Line(600, 12000), Line(40, 900)]), Van(), Day);
        var document = XDocument.Parse(xml);
        var names = new XmlNamespaceManager(new NameTable());
        names.AddNamespace("e", Declarations.Namespace);
        string Attr(string path) => (string)document.XPathEvaluate($"string({path})", names);

        Assert.Empty(Declarations.Validate(xml));
        Assert.Equal(("12345678", "CMD-1"), (Attr("/e:eTransport/@codDeclarant"), Attr("/e:eTransport/@refDeclarant")));
        Assert.Equal(2, document.XPathSelectElements("//e:bunuriTransportate", names).Count()); // o linie de marfă = un bun
        Assert.Equal("600.00", Attr("//e:bunuriTransportate[1]/@greutateBruta"));               // cu două zecimale
        Assert.Equal(("B01TST", "2026-11-19"), (Attr("//e:dateTransport/@nrVehicul"), Attr("//e:dateTransport/@dataTransport")));
        Assert.Equal(("40", "București"), (Attr("//e:locStartTraseuRutier/e:locatie/@codJudet"), Attr("//e:locStartTraseuRutier/e:locatie/@denumireLocalitate")));
        Assert.Equal(("8", "Brașov"), (Attr("//e:locFinalTraseuRutier/e:locatie/@codJudet"), Attr("//e:locFinalTraseuRutier/e:locatie/@denumireLocalitate")));
        Assert.Equal("", Attr("//e:locFinalTraseuRutier/e:locatie/@codPostal")); // ce lipsește nu se trimite gol
        Assert.Null(document.XPathSelectElement("//e:locFinalTraseuRutier/e:locatie", names)!.Attribute("codPostal"));
    }

    [Fact]
    public void DeclarationWithoutCompanyDataFailsTheSchema()
    {
        var xml = new Declarations(new Company(), Depot.Locate("București")).Xml(NewOrder([Line(600, 100)]), Van(), Day);

        Assert.NotEmpty(Declarations.Validate(xml));
    }

    [Fact]
    public void FileNameHasTheDayTheVanTheStopAndTheOrder() =>
        Assert.Equal("eTransport_2026-11-19_B01TST_3_CMD-1.xml", Declarations.FileName(NewOrder([]), 3, Van(), Day));

    private static Order NewOrder(object[] lines, string? cui = "87654321", string? street = "Str. Gării") => new(
        number: "CMD-1",
        receivedAt: new DateTime(2026, 11, 18, 10, 0, 0),
        client: "Client SRL",
        clientCui: cui,
        street: street,
        streetNo: street is not null ? "12" : null,
        postalCode: null,
        city: "Brașov",
        county: "BV",
        zone: "transilvania",
        point: new Point(45.6427, 25.5887),
        packages: [new Package(60, 40, 40, 7)],
        lines: JsonSerializer.SerializeToElement(lines));

    private static Dictionary<string, object> Line(double grossKg, double valueLei) => new()
    {
        ["cn"] = "64041100",
        ["name"] = "Încălțăminte sport",
        ["qty"] = 8,
        ["unit"] = "PR",
        ["netKg"] = Rounding.Round(grossKg * 0.9, 2),
        ["grossKg"] = grossKg,
        ["valueLei"] = valueLei,
    };

    private static Vehicle Van() => new("v1", "B 01 TST", "Dubă", 430, 175, 190);
}
