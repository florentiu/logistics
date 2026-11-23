using System.Text.Json.Nodes;
using Logistics.Domain.Labels;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings;
using Logistics.Domain.Shared;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Snapshots;

/// <summary>
/// Foile pentru colete, față de instantaneele lor. Planul e cel cu mutările din datele fixe, iar
/// firma are toate datele. Din codul QR rămâne ce scrie în el (<c>link</c>); SVG-ul îl face
/// QRCoder.
/// </summary>
public sealed class LabelsSnapshotTest : IAsyncLifetime
{
    private static readonly DateOnly Date = new(2026, 11, 19);

    private readonly InMemoryDomain core = new();
    private PlanService planning = null!;
    private DayPlan day = null!;

    public async ValueTask InitializeAsync()
    {
        planning = core.Service();
        await InMemoryDomain.MoveLikeFixture(planning);
        await planning.SaveSettingsAsync(CompanySettings.Defaults().WithCompany(TestData.Company()));
        day = await planning.PlanAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task LabelsForOrders()
    {
        var labels = core.Labels(planning);
        var result = new JsonObject();
        foreach (var lane in (string[])["flota", "platforma", "curier"])
        {
            result[lane] = Sheets((await labels.ForOrderAsync(FirstWith(lane), Date))!);
        }
        result["tomorrow"] = Sheets((await labels.ForOrderAsync(day.Tomorrow[0].Number, Date))!);
        result["missing"] = await labels.ForOrderAsync("CMD-99999", Date) is null ? null : "?";

        Snapshot.Matches("foi-comenzi", result);
    }

    [Fact]
    public async Task LabelsForTrip()
    {
        var sheets = (await core.Labels(planning).ForTripAsync("v1", Date))!;

        Assert.Null(await core.Labels(planning).ForTripAsync("v9", Date));
        Snapshot.Matches("foi-cursa-v1", new JsonObject
        {
            ["vehicle"] = sheets.Trip.Vehicle.Plate,
            ["labels"] = Sheets(sheets.Labels),
        });
    }

    [Fact]
    public async Task ManualCorrections()
    {
        var labels = core.Labels(planning);
        var order = FirstWith("flota");

        var form = CorrectionForm.Submit(DocumentJson.Read<Dictionary<string, string>>("""
            {"recipient.name": "  Client Corectat  ", "notes": "Fragil", "content.kg": "9,5", "date": "mâine", "transport.stop": "2a", "necunoscut": "x"}
            """));
        await labels.SaveAsync(order, 1, Date, new Dictionary<string, string> { ["recipient.name"] = "Client Corectat", ["notes"] = "Fragil", ["content.kg"] = "9.5" });
        var edited = Sheets((await labels.ForOrderAsync(order, Date))!);
        var keys = await labels.EditedKeysAsync();
        await labels.ResetAsync(order, 1, Date);

        Snapshot.Matches("corecturi-foi", new JsonObject
        {
            ["clean"] = new JsonArray(Map(form.Values), Map(form.Errors)),
            ["edited"] = edited,
            ["editedKeys"] = Strings(keys),
            ["afterReset"] = Strings(await labels.EditedKeysAsync()),
            ["fields"] = new JsonObject(Enum.GetValues<LabelField>().Select(f =>
                KeyValuePair.Create(f.Value, (JsonNode?)new JsonArray(f.Level.Value, f.Label)))),
        });
    }

    /// <summary>Prima comandă din coloana dată („flota”, „platforma” …).</summary>
    private string FirstWith(string lane) => day.Plan.NumbersIn(lane)[0];

    private static JsonObject Map(IReadOnlyDictionary<string, string> values) =>
        new(values.Select(v => KeyValuePair.Create(v.Key, (JsonNode?)v.Value)));

    private static JsonArray Strings(IEnumerable<string> values) => new([.. values.Select(v => (JsonNode?)v)]);

    /// <summary>Foile, fără SVG-ul codului QR.</summary>
    private static JsonArray Sheets(IEnumerable<ParcelLabel> labels) =>
    [
        .. labels.Select(label =>
        {
            var sheet = label.ToJson();
            sheet.Remove("qr");

            return (JsonNode?)sheet;
        }),
    ];
}
