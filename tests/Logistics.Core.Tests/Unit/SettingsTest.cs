using System.Text.Json;
using Logistics.Settings;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using Microsoft.Extensions.Time.Testing;

namespace Logistics.Tests.Unit;

/// <summary>Setările firmei: documentul și valorile lui implicite, fereastra zilei, verificarea formularului și logo-ul.</summary>
public sealed class SettingsTest
{
    [Fact]
    public void DefaultsHaveTheShapeOfTheApi()
    {
        var settings = CompanySettings.Defaults();

        JsonAssert.Equal(JsonSerializer.SerializeToNode(new SettingsDocument(), SettingsDocument.Json)!, settings.ToJson());
        Assert.Equal(
            ["cutoff", "planningEnd", "depot", "bigParcels", "bigM3", "maxRouteKm", "maxDetourKm", "maxDetourBigKm", "costPerKm", "carriers", "company", "smallByZone"],
            settings.ToJson().Select(p => p.Key));
        Assert.Equal("București", settings.Depot.Name);
        Assert.Equal("curier", settings.Rules.SmallCarrierFor("dobrogea").Id);
    }

    [Fact]
    public void ADocumentTakesTheDefaultsForWhatItLacksAndIgnoresUnknownKeys()
    {
        var document = JsonSerializer.Deserialize<SettingsDocument>("""{"cutoff": "15:30", "cheieNecunoscuta": 1}""", SettingsDocument.Json)!;

        Assert.Equal(new SettingsDocument { Cutoff = "15:30" }.Cutoff, document.Cutoff);
        Assert.Equal(new SettingsDocument().CostPerKm, document.CostPerKm);
        Assert.Equal(["platforma", "curier"], document.Carriers.Select(c => c.Id));
    }

    [Fact]
    public void TheDayRunsFromYesterdaysCutoffToTodaysCutoff()
    {
        var window = CompanySettings.From(new SettingsDocument { Cutoff = "15:30" }).WindowFor(new DateOnly(2026, 11, 18));

        Assert.Equal((new DateTime(2026, 11, 17, 15, 30, 0), new DateTime(2026, 11, 18, 15, 30, 0)), window);
    }

    [Fact]
    public void TheValidatorSaysWhatIsWrongPerField()
    {
        var sent = new SettingsDocument
        {
            Cutoff = "25:00",
            PlanningEnd = "10:00",
            Depot = "Atlantida",
            BigParcels = -1,
            Carriers = [new CarrierDocument { Id = "platforma", Name = "", PerParcel = -2, Integration = "api-necunoscut" }],
            Company = new Company(Name: "", Cui: "RO12a"),
            SmallByZone = new Dictionary<string, string> { ["banat"] = "flota" },
        };

        var errors = Validate(sent);

        Assert.Equal("Ora nu e validă.", errors["Cutoff"]);
        Assert.Equal("Alege o localitate din listă.", errors["Depot"]);
        Assert.Equal(SettingsValidator.Positive, errors["BigParcels"]);
        Assert.Equal("Completează denumirea firmei.", errors["Company.Name"]);
        Assert.Equal("CUI-ul are doar cifre (fără RO).", errors["Company.Cui"]);
        Assert.Equal("Completează numele transportatorului.", errors["Carriers[0].Name"]);
        Assert.Equal(SettingsValidator.Positive, errors["Carriers[0].PerParcel"]);
        Assert.Equal("Alege una dintre integrări.", errors["Carriers[0].Integration"]);
        Assert.Equal("Alege un transportator.", errors["SmallByZone[banat]"]);
        Assert.Equal("Alege un transportator.", errors["SmallByZone[moldova]"]); // lipsă: tot greșit
        Assert.Empty(Validate(Valid()));
    }

    [Fact]
    public void AnEmptyNumberIsRefusedNotTakenAsZero()
    {
        var sent = Valid() with { MaxRouteKm = null, Carriers = [Valid().Carriers[0] with { PerParcel = null }] };

        var errors = Validate(sent);

        Assert.Equal(SettingsValidator.Positive, errors["MaxRouteKm"]);
        Assert.Equal(SettingsValidator.Positive, errors["Carriers[0].PerParcel"]);
    }

    [Fact]
    public void ConfirmationMustComeAfterTheCutoff()
    {
        var errors = Validate(Valid() with { Cutoff = "16:00", PlanningEnd = "15:00" });

        Assert.Equal([KeyValuePair.Create("PlanningEnd", "Trebuie să fie după ora limită pentru comenzi.")], errors);
    }

    [Fact]
    public void TheSubmissionIsTrimmedAndKeepsTheUploadedLogo()
    {
        var current = CompanySettings.Defaults().WithCompany(new Company(Name: "Firma", LogoFile: "logo-firma.png", LogoVersion: 7));

        var (prepared, _) = SettingsSubmission.Prepare(Valid() with { Depot = " Brașov ", Company = new Company(Name: "  Firma Nouă ", Cui: "RO12345678") }, current);

        Assert.Equal("Brașov", prepared.Depot);
        Assert.Equal(new Company(Name: "Firma Nouă", Cui: "12345678", LogoFile: "logo-firma.png", LogoVersion: 7), prepared.Company);
        Assert.Empty(Validate(prepared));
    }

    [Fact]
    public async Task LogoChangesOnlyTheLogo()
    {
        var store = new SettingsStore(new InMemorySettings(), new FakeTimeProvider(DateTimeOffset.FromUnixTimeSeconds(1763478000)));
        await store.SaveAsync(CompanySettings.Defaults().WithCompany(new Company(Name: "Firma")));

        await store.SetLogoAsync("logo-firma.png");
        var company = (await store.LoadAsync()).Company;
        Assert.Equal(("Firma", "logo-firma.png", 1763478000L), (company.Name, company.LogoFile, company.LogoVersion));

        await store.SetLogoAsync("");
        Assert.False((await store.LoadAsync()).Company.HasLogo);
        Assert.Equal(0, (await store.LoadAsync()).Company.LogoVersion);
    }

    [Fact]
    public async Task WhatIsSavedIsReadBackAndAResetGoesBackToTheDefaults()
    {
        var store = new SettingsStore(new InMemorySettings(), new FakeTimeProvider());
        var saved = CompanySettings.From(Valid() with { Depot = "Brașov", MaxDetourKm = 20 });

        await store.SaveAsync(saved);
        JsonAssert.Equal(saved.ToJson(), (await store.LoadAsync()).ToJson());

        await store.ResetAsync();
        JsonAssert.Equal(CompanySettings.Defaults().ToJson(), (await store.LoadAsync()).ToJson());
    }

    [Theory]
    [InlineData("12345678", true)]
    [InlineData("1234567890123", true)]
    [InlineData("1", false)]
    [InlineData("RO12345678", false)]
    [InlineData("12a", false)]
    public void CuiIsDigitsOnly(string cui, bool valid) => Assert.Equal(valid, Company.IsValidCui(cui));

    [Fact]
    public void UnknownDepotFallsBackToTheDefault() => Assert.Equal(Depot.DefaultCity, Depot.Locate("nu există").Name);

    /// <summary>Valorile implicite, cu firma completată: trec de verificare.</summary>
    private static SettingsDocument Valid() => new() { Company = new Company(Name: "Firma Test SRL") };

    private static Dictionary<string, string> Validate(SettingsDocument settings) =>
        new SettingsValidator().Validate(settings).Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.First().ErrorMessage);
}
