using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Warehouse.Rotation;

namespace Logistics.Domain.Settings;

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
    /// <summary>Regula de rotație a stocului pentru produsele fără una pe fișă.</summary>
    public RotationRule Rotation { get; init; } = StockRotation.Default;

    private static readonly SettingsDocument Implicit = new();

    /// <summary>Valorile implicite (până se salvează ceva din Setări).</summary>
    public static CompanySettings Defaults() => From(Implicit);

    /// <summary>Din documentul salvat (deja verificat la salvare, <see cref="SettingsValidator"/>); un prag lipsă ia valoarea implicită.</summary>
    public static CompanySettings From(SettingsDocument document) => new(
        Cutoff: document.Cutoff,
        PlanningEnd: document.PlanningEnd,
        Depot: Depot.Locate(document.Depot),
        Rules: new PlanningRules(
            BigParcels: document.BigParcels ?? Implicit.BigParcels!.Value,
            BigM3: document.BigM3 ?? Implicit.BigM3!.Value,
            MaxRouteKm: document.MaxRouteKm ?? Implicit.MaxRouteKm!.Value,
            MaxDetourKm: document.MaxDetourKm ?? Implicit.MaxDetourKm!.Value,
            MaxDetourBigKm: document.MaxDetourBigKm ?? Implicit.MaxDetourBigKm!.Value,
            CostPerKm: document.CostPerKm ?? Implicit.CostPerKm!.Value,
            Carriers: new Carriers(document.Carriers.Select(c => c.ToCarrier())),
            SmallByZone: new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(document.SmallByZone))),
        Company: document.Company)
    {
        Rotation = StockRotation.Find(document.Rotation) ?? StockRotation.Default,
    };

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
        Rotation = Rotation.Key,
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
