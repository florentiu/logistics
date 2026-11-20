using Tms.ETransport;
using Tms.Planning;
using Tms.Settings;
using Tms.Shared;
using Tms.Tests.Support;
using Tms.Tests.Support.InMemory;

namespace Tms.Tests.Unit;

/// <summary>
/// Declarațiile e-Transport pentru cursa unei dube, pe planul zilei de test (18.11.2026,
/// transport pe 19.11).
/// </summary>
public sealed class TripDeclarationsTest
{
    private static readonly DateOnly Day = new(2026, 11, 19);

    [Fact]
    public async Task SummaryHasEveryStopInOrder()
    {
        var (declarations, trip) = await Declarations();
        var summary = await declarations.SummaryAsync("v1", Day);
        var consignments = summary["consignments"]!.AsArray();

        Assert.Equal(Enumerable.Range(1, trip.Stops.Count), consignments.Select(c => c!["stop"].ReadInt32()));
        Assert.Equal(trip.Stops.Select(s => s.Order.Number), consignments.Select(c => c!["id"].ReadString()));
        Assert.Empty(summary["missingCompany"]!.AsArray());
        Assert.False(summary["planConfirmed"]!.GetValue<bool>());
        Assert.Equal(("B01TMS", "2026-11-19"), (summary["vehicle"]!["plateCode"].ReadString(), summary["date"].ReadString()));
        Assert.All(consignments, c => Assert.True(c!["valid"]!.GetValue<bool>())); // firma are toate datele
    }

    [Fact]
    public async Task OneDeclarationPerStopWithItsFileName()
    {
        var (declarations, trip) = await Declarations();
        var stop = trip.Stops[1];

        var file = await declarations.DeclarationAsync("v1", stop.Order.Number, Day);

        Assert.Equal($"eTransport_2026-11-19_B01TMS_2_{stop.Order.Number}.xml", file.Name);
        Assert.Empty(Tms.ETransport.Declarations.Validate(file.Xml));
    }

    [Fact]
    public async Task OrderThatIsNotOnTheTripIsRefused()
    {
        var (declarations, _) = await Declarations();

        var refused = await Assert.ThrowsAsync<OrderNotOnTripException>(() => declarations.DeclarationAsync("v1", "CMD-99999", Day));
        Assert.Equal("Comanda CMD-99999 nu e pe cursa B 01 TMS.", refused.Message);
    }

    [Fact]
    public async Task VanWithoutATripIsRefused()
    {
        var (declarations, _) = await Declarations();

        await Assert.ThrowsAsync<TripNotFoundException>(() => declarations.SummaryAsync("v9", Day));
    }

    [Fact]
    public async Task MissingCompanyDataIsExplainedNotDumpedAsSchemaErrors()
    {
        var (declarations, trip) = await Declarations(withCompany: false);

        var refused = await Assert.ThrowsAsync<InvalidDeclarationException>(() => declarations.DeclarationAsync("v1", trip.Stops[0].Order.Number, Day));
        Assert.Equal("Completează în Setări: denumirea firmei, CUI-ul firmei, strada depozitului.", refused.Message);
    }

    [Fact]
    public async Task ArchiveCanKeepOnlyTheConsignmentsOverTheLimit()
    {
        // pe cursa v3, o singură partidă din 9 trece de prag
        var (declarations, trip) = await Declarations("v3");
        var required = trip.Stops.Where(s => Tms.ETransport.Declarations.IsRequired(s.Order)).ToList();
        Assert.Single(required);
        Assert.True(trip.Stops.Count > 1);

        var all = await declarations.ArchiveAsync("v3", Day, onlyRequired: false);
        var only = await declarations.ArchiveAsync("v3", Day, onlyRequired: true);

        Assert.Equal(trip.Stops.Count, all.Files.Count);
        Assert.Equal([$"eTransport_2026-11-19_B03TMS_{required[0].Stop}_{required[0].Order.Number}.xml"], only.Files.Keys);
        Assert.Equal(("eTransport_2026-11-19_B03TMS.zip", "eTransport_2026-11-19_B03TMS_obligatorii.zip"), (all.Name, only.Name));
    }

    [Fact]
    public async Task ArchiveWithNothingOverTheLimitIsRefused()
    {
        var (declarations, _) = await Declarations(); // pe cursa v1 nicio partidă nu trece de prag

        await Assert.ThrowsAsync<NothingToDeclareException>(() => declarations.ArchiveAsync("v1", Day, onlyRequired: true));
    }

    private static async Task<(TripDeclarations Declarations, Trip Trip)> Declarations(string vehicle = "v1", bool withCompany = true)
    {
        var planning = new InMemoryTms().Service();
        if (withCompany)
        {
            await planning.SaveSettingsAsync(CompanySettings.Defaults().WithCompany(TestData.Company()));
        }

        return (new TripDeclarations(planning), (await planning.PlanAsync()).Plan.Trip(vehicle)!);
    }
}
