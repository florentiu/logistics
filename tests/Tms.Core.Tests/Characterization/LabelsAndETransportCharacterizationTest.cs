using System.Text.Json.Nodes;
using Tms.ETransport;
using Tms.Labels;
using Tms.Planning;
using Tms.Settings;
using Tms.Tests.Support;
using Tms.Tests.Support.InMemory;

namespace Tms.Tests.Characterization;

/// <summary>
/// Foile pentru colete și declarațiile e-Transport, față de ce a fotografiat PHP. Planul e cel
/// cu mutările din fixture, iar firma are toate datele. Codurile QR se compară după amprentă:
/// SVG-ul trebuie să fie identic.
/// </summary>
public sealed class LabelsAndETransportCharacterizationTest : IAsyncLifetime
{
    private const string Date = "2026-11-19";

    private readonly InMemoryTms tms = new();
    private PlanService planning = null!;
    private DayPlan day = null!;

    public async ValueTask InitializeAsync()
    {
        planning = tms.Service();
        await InMemoryTms.MoveLikeFixture(planning);
        await planning.SaveSettingsAsync(CompanySettings.Defaults().WithCompany(TestData.Company()));
        day = await planning.PlanAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task LabelsForOrders()
    {
        var labels = tms.Labels(planning);
        var result = new JsonObject();
        foreach (var lane in (string[])["flota", "platforma", "curier"])
        {
            result[lane] = Golden.WithoutQr((await labels.ForOrderAsync(FirstWith(lane), Date))!);
        }
        result["tomorrow"] = Golden.WithoutQr((await labels.ForOrderAsync(day.Tomorrow[0].Number, Date))!);
        result["missing"] = await labels.ForOrderAsync("CMD-99999", Date) is null ? null : "?";

        Golden.AssertMatches("foi-comenzi", result);
    }

    [Fact]
    public async Task LabelsForTrip()
    {
        var sheets = (await tms.Labels(planning).ForTripAsync("v1", Date))!;

        Assert.Null(await tms.Labels(planning).ForTripAsync("v9", Date));
        Golden.AssertMatches("foi-cursa-v1", new JsonObject
        {
            ["vehicle"] = sheets.Trip.Vehicle.Plate,
            ["labels"] = Golden.WithoutQr(sheets.Labels),
        });
    }

    [Fact]
    public async Task ManualCorrections()
    {
        var labels = tms.Labels(planning);
        var order = FirstWith("flota");

        var form = CorrectionForm.Submit(JsonNode.Parse("""
            {"recipient.name": "  Client Corectat  ", "notes": "Fragil", "content.kg": "9,5", "date": "mâine", "transport.stop": "2a", "necunoscut": "x"}
            """)!.AsObject());
        await labels.SaveAsync(order, 1, Date, new Dictionary<string, string> { ["recipient.name"] = "Client Corectat", ["notes"] = "Fragil", ["content.kg"] = "9.5" });
        var edited = Golden.WithoutQr((await labels.ForOrderAsync(order, Date))!);
        var keys = await labels.EditedKeysAsync();
        await labels.ResetAsync(order, 1, Date);

        Golden.AssertMatches("corecturi-foi", new JsonObject
        {
            ["clean"] = new JsonArray(Map(form.Values), Map(form.Errors)),
            ["edited"] = edited,
            ["editedKeys"] = Strings(keys),
            ["afterReset"] = Strings(await labels.EditedKeysAsync()),
            ["fields"] = new JsonObject(Enum.GetValues<LabelField>().Select(f =>
                KeyValuePair.Create(f.Value, (JsonNode?)new JsonArray(f.Level.Value, f.Label)))),
        });
    }

    [Fact]
    public void ETransportForTrip()
    {
        var trip = day.Plan.Trip("v1")!;
        var declarations = new Declarations(day.Settings.Company, day.Settings.Depot);
        var transportDay = new DateOnly(2026, 11, 19);

        var consignments = new JsonArray();
        foreach (var stop in trip.Stops)
        {
            var xml = declarations.Xml(stop.Order, trip.Vehicle, transportDay);
            var consignment = Declarations.Summary(stop.Order, stop.Stop).ToJson();
            consignment["errors"] = Strings(Declarations.Validate(xml));
            consignment["file"] = Declarations.FileName(stop.Order, stop.Stop, trip.Vehicle, transportDay);
            consignment["xml"] = xml;
            consignments.Add(consignment);
        }
        var empty = new Declarations(new Company(), Depot.Locate("București"));

        Golden.AssertMatches("etransport-v1", new JsonObject
        {
            ["missingCompany"] = Strings(declarations.MissingCompanyData()),
            ["missingEmpty"] = Strings(empty.MissingCompanyData()),
            ["invalidXml"] = Strings(Declarations.Validate(empty.Xml(trip.Stops[0].Order, trip.Vehicle, transportDay))),
            ["plate"] = Declarations.Plate("B 01 TMS"),
            ["declarations"] = consignments,
        });
    }

    /// <summary>Prima comandă din coloana dată („flota”, „platforma” …).</summary>
    private string FirstWith(string lane) => day.Plan.NumbersIn(lane)[0];

    private static JsonObject Map(IReadOnlyDictionary<string, string> values) =>
        new(values.Select(v => KeyValuePair.Create(v.Key, (JsonNode?)v.Value)));

    private static JsonArray Strings(IEnumerable<string> values) => new([.. values.Select(v => (JsonNode?)v)]);
}
