using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tms.Transport;

namespace Tms.Settings;

/// <summary>
/// Setările firmei: programul zilei, depozitul, regulile planificării și firma. Se fac din
/// documentul salvat (<see cref="SettingsDocument"/>), care dă și forma din API.
/// </summary>
/// <param name="Cutoff">HH:MM, ora limită pentru comenzile zilei.</param>
/// <param name="PlanningEnd">HH:MM, până când se confirmă planul.</param>
/// <param name="Depot">Depozitul.</param>
/// <param name="Rules">Pragurile și transportatorii.</param>
/// <param name="Company">Firma.</param>
public sealed record CompanySettings(string Cutoff, string PlanningEnd, Depot Depot, PlanningRules Rules, Company Company)
{
    /// <summary>Valorile implicite (până se salvează ceva din Setări).</summary>
    public static CompanySettings Defaults() => From(new SettingsDocument());

    /// <summary>Din documentul salvat (deja verificat la salvare, <see cref="SettingsValidator"/>).</summary>
    public static CompanySettings From(SettingsDocument document) => new(
        Cutoff: document.Cutoff,
        PlanningEnd: document.PlanningEnd,
        Depot: Depot.Locate(document.Depot),
        Rules: new PlanningRules(
            BigParcels: document.BigParcels,
            BigM3: document.BigM3,
            MaxRouteKm: document.MaxRouteKm,
            MaxDetourKm: document.MaxDetourKm,
            MaxDetourBigKm: document.MaxDetourBigKm,
            CostPerKm: document.CostPerKm,
            Carriers: new Carriers(document.Carriers.Select(c => c.ToCarrier())),
            SmallByZone: new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(document.SmallByZone))),
        Company: document.Company);

    /// <summary>[început, sfârșit) pentru planul zilei: de ieri la ora limită până în ziua aceea la ora limită.</summary>
    public (DateTime From, DateTime To) WindowFor(DateOnly day)
    {
        var cutoff = TimeOnly.ParseExact(Cutoff, "HH:mm", CultureInfo.InvariantCulture);
        var to = day.ToDateTime(cutoff);

        return (to.AddDays(-1), to);
    }

    public CompanySettings WithCompany(Company company) => this with { Company = company };

    /// <summary>Documentul de salvat (și forma din API).</summary>
    public SettingsDocument ToDocument() => new()
    {
        Cutoff = Cutoff,
        PlanningEnd = PlanningEnd,
        Depot = Depot.Name,
        BigParcels = Rules.BigParcels,
        BigM3 = Rules.BigM3,
        MaxRouteKm = Rules.MaxRouteKm,
        MaxDetourKm = Rules.MaxDetourKm,
        MaxDetourBigKm = Rules.MaxDetourBigKm,
        CostPerKm = Rules.CostPerKm,
        Carriers = [.. Rules.Carriers.All.Select(CarrierDocument.From)],
        Company = Company,
        SmallByZone = Rules.SmallByZone,
    };

    /// <summary>Forma din API (în planul zilei și în pagina Setări).</summary>
    public JsonObject ToJson() => JsonSerializer.SerializeToNode(ToDocument(), SettingsDocument.Json)!.AsObject();
}
