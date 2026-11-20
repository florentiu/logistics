using System.Text.Json.Nodes;
using Tms.ETransport;
using Tms.Planning;
using Tms.Settings;
using Tms.Tests.Support;
using Tms.Tests.Support.InMemory;

namespace Tms.Tests.Characterization;

/// <summary>
/// Declarațiile e-Transport (și, cu stratul Labels, foile pentru colete), față de ce a
/// fotografiat PHP. Planul e cel cu mutările din fixture, iar firma are toate datele.
/// </summary>
public sealed class LabelsAndETransportCharacterizationTest : IAsyncLifetime
{
    private static readonly DateOnly Date = new(2026, 11, 19);

    private DayPlan day = null!;

    public async ValueTask InitializeAsync()
    {
        var planning = new InMemoryTms().Service();
        await InMemoryTms.MoveLikeFixture(planning);
        await planning.SaveSettingsAsync(CompanySettings.Defaults().WithCompany(TestData.Company()));
        day = await planning.PlanAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public void ETransportForTrip()
    {
        var trip = day.Plan.Trip("v1")!;
        var declarations = new Declarations(day.Settings.Company, day.Settings.Depot);

        var consignments = new JsonArray();
        foreach (var stop in trip.Stops)
        {
            var xml = declarations.Xml(stop.Order, trip.Vehicle, Date);
            var consignment = Declarations.Summary(stop.Order, stop.Stop).ToJson();
            consignment["errors"] = Strings(Declarations.Validate(xml));
            consignment["file"] = Declarations.FileName(stop.Order, stop.Stop, trip.Vehicle, Date);
            consignment["xml"] = xml;
            consignments.Add(consignment);
        }
        var empty = new Declarations(new Company(), Depot.Locate("București"));

        Golden.AssertMatches("etransport-v1", new JsonObject
        {
            ["missingCompany"] = Strings(declarations.MissingCompanyData()),
            ["missingEmpty"] = Strings(empty.MissingCompanyData()),
            ["invalidXml"] = Strings(Declarations.Validate(empty.Xml(trip.Stops[0].Order, trip.Vehicle, Date))),
            ["plate"] = Declarations.Plate("B 01 TMS"),
            ["declarations"] = consignments,
        });
    }

    private static JsonArray Strings(IEnumerable<string> values) => new([.. values.Select(v => (JsonNode?)v)]);
}
