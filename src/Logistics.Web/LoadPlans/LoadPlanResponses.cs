using Logistics.Domain.LoadPlans;
using Logistics.Web.Warehouse;

namespace Logistics.Web.LoadPlans;

/// <summary>O simulare: documentul ei (spațiul, marfa, pozițiile), cu versiunea peste care se salvează.</summary>
public sealed record LoadPlanResponse(LoadPlan Plan);

/// <summary>
/// O simulare din listă: spațiul, câte bucăți are marfa și câte sunt puse, cât din volum și ce greutate ocupă
/// cele puse, când și cine a salvat-o ultima dată.
/// </summary>
public sealed record LoadPlanEntry(
    int Id,
    string Name,
    CargoSpace Space,
    int Units,
    int Placed,
    double PlacedVolumeRatio,
    decimal PlacedWeight,
    DateTimeOffset SavedAt,
    string SavedBy)
{
    public static LoadPlanEntry From(LoadPlan plan) => new(
        plan.Id ?? throw new ArgumentException("O simulare din bază are id.", nameof(plan)),
        plan.Name,
        plan.Space,
        plan.Units,
        plan.Placements.Count,
        plan.PlacedVolumeRatio,
        plan.PlacedWeight,
        plan.SavedAt,
        plan.SavedBy);
}

/// <summary>Simulările, cele salvate mai recent întâi, pe pagini.</summary>
public sealed record LoadPlansResponse(IReadOnlyList<LoadPlanEntry> Plans, int Page, int PerPage, int Total);

/// <summary>Spațiile standard (<see cref="CargoSpaces"/>), cu valorile lor de pornire.</summary>
public sealed record CargoSpacesResponse(IReadOnlyList<CargoSpace> Spaces);

/// <summary>Produsele găsite, cu paletul plin din fișă.</summary>
public sealed record LoadPlanProductsResponse(IReadOnlyList<ProductSheetResponse> Products);
