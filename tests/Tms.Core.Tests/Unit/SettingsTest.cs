using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using Tms.Settings;
using Tms.Shared;
using Tms.Tests.Support;
using Tms.Tests.Support.InMemory;

namespace Tms.Tests.Unit;

/// <summary>Setările firmei: valorile implicite, fereastra zilei, formularul și logo-ul.</summary>
public sealed class SettingsTest
{
    [Fact]
    public void DefaultsHaveTheShapeOfTheApi()
    {
        var settings = CompanySettings.Defaults();

        JsonAssert.Equal(CompanySettings.DefaultValues(), settings.ToJson());
        Assert.Equal("București", settings.Depot.Name);
        Assert.Equal("curier", settings.Rules.SmallCarrierFor("dobrogea").Id);
    }

    [Fact]
    public void KeysFromOlderVersionsAreIgnored()
    {
        // dinainte de transportatori: doar tarifele platformei și curierului
        var settings = CompanySettings.FromArray(new JsonObject
        {
            ["bigKg"] = 500,
            ["rates"] = new JsonObject { ["platforma"] = new JsonObject { ["perParcel"] = 20, ["perKg"] = 1 } },
        }).ToJson();

        Assert.False(settings.ContainsKey("bigKg"));
        Assert.False(settings.ContainsKey("rates"));
        Assert.Equal(
            [("platforma", "Platformă curierat", 20.0), ("curier", "Curier", 16.0)],
            settings["carriers"]!.AsArray().Select(c => (c!["id"].ReadString(), c["name"].ReadString(), c["perParcel"].ReadDouble())));
    }

    [Fact]
    public void TheDayRunsFromYesterdaysCutoffToTodaysCutoff()
    {
        var window = CompanySettings.FromArray(new JsonObject { ["cutoff"] = "15:30" }).WindowFor(new DateOnly(2026, 11, 18));

        Assert.Equal((new DateTime(2026, 11, 17, 15, 30, 0), new DateTime(2026, 11, 18, 15, 30, 0)), window);
    }

    [Fact]
    public void FormRejectsBadValuesAndKeepsTheDefaultsForThem()
    {
        var form = SettingsForm.Submit(DefaultsWith(new JsonObject
        {
            ["cutoff"] = "25:00",
            ["planningEnd"] = "10:00",
            ["depot"] = "Brașov",
            ["company"] = new JsonObject { ["name"] = "Firma", ["cui"] = "RO12a" },
        }), CompanySettings.Defaults());

        Assert.False(form.IsValid);
        Assert.Equal([("cutoff", "Ora nu e validă."), ("company.cui", "CUI-ul are doar cifre (fără RO).")], Pairs(form.Errors));
        Assert.Equal("16:00", form.Settings().Cutoff);         // greșit → implicit
        Assert.Equal("Brașov", form.Settings().Depot.Name);    // bun → păstrat
    }

    [Fact]
    public void ConfirmationMustComeAfterTheCutoff()
    {
        var form = SettingsForm.Submit(DefaultsWith(new JsonObject
        {
            ["cutoff"] = "16:00",
            ["planningEnd"] = "15:00",
            ["company"] = new JsonObject { ["name"] = "Firma" },
        }), CompanySettings.Defaults());

        Assert.Equal([("planningEnd", "Trebuie să fie după ora limită pentru comenzi.")], Pairs(form.Errors));
    }

    [Fact]
    public void FormKeepsTheUploadedLogo()
    {
        var current = CompanySettings.Defaults().WithCompany(new Company(Name: "Firma", LogoFile: "logo-firma.png", LogoVersion: 7));
        var company = SettingsForm.Submit(DefaultsWith(new JsonObject
        {
            ["company"] = new JsonObject { ["name"] = "Firma Nouă", ["cui"] = "RO12345678" },
        }), current).Settings().Company;

        Assert.Equal(("Firma Nouă", "12345678", "logo-firma.png", 7L), (company.Name, company.Cui, company.LogoFile, company.LogoVersion));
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

    [Theory]
    [InlineData("12345678", true)]
    [InlineData("1234567890123", true)]
    [InlineData("1", false)]
    [InlineData("RO12345678", false)]
    [InlineData("12a", false)]
    public void CuiIsDigitsOnly(string cui, bool valid) => Assert.Equal(valid, Company.IsValidCui(cui));

    [Fact]
    public void UnknownDepotFallsBackToTheDefault() => Assert.Equal(Depot.DefaultCity, Depot.Locate("nu există").Name);

    /// <summary>Valorile implicite, cu câteva câmpuri înlocuite (ca <c>[...] + Settings::DEFAULTS</c> în PHP).</summary>
    private static JsonObject DefaultsWith(JsonObject changes)
    {
        var input = CompanySettings.DefaultValues();
        foreach (var (key, value) in changes)
        {
            input[key] = value?.DeepClone();
        }

        return input;
    }

    private static List<(string, string)> Pairs(IReadOnlyDictionary<string, string> errors) => [.. errors.Select(e => (e.Key, e.Value))];
}
