using System.Text.Json.Nodes;
using Tms.Planning;
using Tms.Settings;
using Tms.Tests.Support;
using Tms.Tests.Support.InMemory;

namespace Tms.Tests.Characterization;

/// <summary>
/// Comportamentul planificării, față de ce a fotografiat PHP (tests/Support/golden/). Datele
/// și ora sunt fixe (18.11.2026, 17:00). În PHP prin baza de date; aici în memorie, cu aceleași
/// date. Ziua confirmată (zi-confirmata.json) citește tabelele direct, deci e în Tms.Web.Tests.
/// </summary>
public sealed class PlanningCharacterizationTest
{
    [Fact]
    public async Task PlanWithMoves()
    {
        var service = new InMemoryTms().Service();
        var moves = await InMemoryTms.MoveLikeFixture(service);
        var plan = await service.PlanAsync();

        Assert.Equal(moves.Count, plan.MovesCount);
        Golden.AssertMatches("plan-cu-mutari", plan.ToJson());
    }

    [Fact]
    public async Task PlanWithoutMoves()
    {
        var service = new InMemoryTms().Service();
        await InMemoryTms.MoveLikeFixture(service);
        await service.ClearMovesAsync();

        Golden.AssertMatches("plan-fara-mutari", (await service.PlanAsync()).ToJson());
    }

    [Fact]
    public async Task MoveTargets()
    {
        var service = new InMemoryTms().Service();
        JsonNode?[] targets = [null, "", "flota", "platforma", "curier", "neplanificat", "maine", "vehicle:v1", "vehicle:v9", "xyz", 123];

        var checks = new JsonArray();
        foreach (var target in targets)
        {
            checks.Add(new JsonArray(target?.DeepClone(), await service.IsTargetAsync(target)));
        }
        Golden.AssertMatches("tinte-mutari", checks);

        var numbers = InMemoryTms.WindowNumbers();
        await service.MoveAsync([numbers[1], numbers[2]], MoveTarget.ToCarrier("curier"));
        await service.MoveAsync([numbers[2]], null);
        Assert.Equal([KeyValuePair.Create(numbers[1], "curier")], (await service.MovesAsync()).Select(m => KeyValuePair.Create(m.Key, m.Value.ToString())));
    }

    [Fact]
    public void Locations() => Golden.AssertMatches("localitati", new JsonObject
    {
        ["cities"] = new JsonArray([.. Geo.Locations.CityNames().Select(name => (JsonNode?)name)]),
        ["depot"] = Depot.Locate("nu există").ToJson(),
    });

    /// <summary>În PHP prin PlanService, care pentru setări doar trimite mai departe la SettingsStore.</summary>
    [Fact]
    public async Task Settings()
    {
        var store = new SettingsStore(new InMemorySettings(), TestClock.At(new DateTime(2026, 11, 18, 10, 0, 0)));
        JsonAssert.Equal(CompanySettings.DefaultValues(), (await store.LoadAsync()).ToJson());

        var valid = CompanySettings.DefaultValues();
        valid["company"]!["name"] = "Firma Test SRL";
        valid["company"]!["cui"] = "RO12345678";
        valid["depot"] = "Brașov";
        valid["maxDetourKm"] = "20";
        var form = SettingsForm.Submit(valid, await store.LoadAsync());
        Assert.Empty(form.Errors);
        var clean = form.Settings();

        var invalid = JsonNode.Parse("""
            {
                "cutoff": "25:00",
                "planningEnd": "10:00",
                "depot": "Atlantida",
                "bigParcels": -1,
                "carriers": [{"id": "platforma", "name": "", "perParcel": "x", "integration": "api-necunoscut"}],
                "company": {"name": "", "cui": "12a"},
                "smallByZone": {"banat": "flota"}
            }
            """)!.AsObject();

        await store.SaveAsync(clean);
        var saved = await store.LoadAsync();

        await store.SetLogoAsync("logo-firma.png");
        var withLogo = (await store.LoadAsync()).Company;
        Assert.Equal("logo-firma.png", withLogo.LogoFile);
        Assert.True(withLogo.LogoVersion > 0);
        Assert.Equal("Brașov", (await store.LoadAsync()).Depot.Name); // logo-ul nu atinge restul setărilor

        await store.ResetAsync();
        var rejected = SettingsForm.Submit(invalid, await store.LoadAsync());

        Golden.AssertMatches("setari", new JsonObject
        {
            ["clean"] = clean.ToJson(),
            ["invalid"] = new JsonArray(
                rejected.Settings().ToJson(),
                new JsonObject(rejected.Errors.Select(e => KeyValuePair.Create(e.Key, (JsonNode?)e.Value)))),
            ["saved"] = saved.ToJson(),
            ["reset"] = (await store.LoadAsync()).ToJson(),
        });
    }
}
