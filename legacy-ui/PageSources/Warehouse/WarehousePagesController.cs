using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Web.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Paginile Razor din Depozit: locațiile în 3D și configurația, randate pe server (<c>Assets/pages/warehouse.js</c>
/// face pașii prin <see cref="WarehouseApiController"/> și <see cref="PickingApiController"/>). Harta locațiilor și
/// etichetele lor sunt în aplicația React (<see cref="LocationsApiController"/>), ca stocul, produsele, depozitarea,
/// culegerea, inventarul și mișcările.
/// </summary>
public sealed class WarehousePagesController(IWarehouseRepository warehouse, TimeProvider clock) : Controller
{
    /// <summary>
    /// Depozitul desenat după configurația publicată (sau cea de pornire), cu stocul pe el și rezultatele căutării
    /// (<c>?q=</c>, cod sau produs) scoase în evidență. Se poate simula culegerea unei liste (<c>?pick=</c> id-ul ei):
    /// traseul stivuitorului, desenat și cronometrat.
    /// </summary>
    [HttpGet("warehouse/locations")]
    public async Task<IActionResult> LocationsAsync(
        [FromServices] LayoutService layouts,
        [FromServices] WarehouseService service,
        [FromServices] IPickRepository picks,
        [FromQuery] string? q,
        [FromQuery] int? pick,
        CancellationToken cancellationToken)
    {
        var query = (q ?? "").Trim();
        var locations = await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false);
        var stock = await warehouse.StockAsync(cancellationToken).ConfigureAwait(false);
        var search = new LocationSearch(query, stock.ToLookup(item => item.Location, StringComparer.Ordinal));
        IReadOnlyList<Location> results = search.IsSearching ? search.Racks(locations) : [];
        var published = await layouts.PublishedAsync(cancellationToken).ConfigureAwait(false);
        var layout = published?.Layout ?? await layouts.CurrentAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetLocalNow();
        var activity = await warehouse.PicksFromAsync(now.AddDays(-LocationsScene.ActivityDays), now, cancellationToken).ConfigureAwait(false);
        var picking = new PickSimulation(
            await picks.WithStatusAsync(PickStatus.Open, cancellationToken).ConfigureAwait(false),
            pick is { } id ? await picks.FindAsync(id, cancellationToken).ConfigureAwait(false) : null,
            await service.PlanAsync(cancellationToken).ConfigureAwait(false));
        var scene = LocationsScene.Json(
            layout,
            published?.Number,
            locations,
            stock,
            search.IsSearching ? results : null,
            activity,
            await service.FillAsync(cancellationToken).ConfigureAwait(false),
            (await warehouse.LotsAsync(cancellationToken).ConfigureAwait(false)).ToLookup(lot => lot.Location, StringComparer.Ordinal),
            DateOnly.FromDateTime(now.DateTime),
            picking);

        ViewData["Title"] = "Locații";

        return View("~/Views/Warehouse/Locations.cshtml", new LocationsPage(query, results, locations.Count(location => location.IsBlocked), scene));
    }

    /// <summary>
    /// Configurația depozitului: editorul (hala, rafturile, zonele, rampele, echipamentele, clasele de
    /// marfă), cu ciorna, publicarea și versiunile (<c>Assets/pages/layout.js</c>, cu
    /// <see cref="LayoutApiController"/>). O vede oricine; doar administratorul o schimbă.
    /// </summary>
    [HttpGet("warehouse/layout")]
    public async Task<IActionResult> LayoutAsync(
        [FromServices] LayoutService layouts,
        [FromServices] IAuthorizationService authorization,
        CancellationToken cancellationToken)
    {
        var canEdit = (await authorization.AuthorizeAsync(User, Permissions.ChangeSettings).ConfigureAwait(false)).Succeeded;
        var state = await LayoutJson.StateAsync(layouts, canEdit, cancellationToken).ConfigureAwait(false);

        ViewData["Title"] = "Configurație";

        // codificatorul implicit scrie „<” ca secvență Unicode: textul nu poate închide elementul script
        return View("~/Views/Warehouse/Layout.cshtml", new LayoutPage(canEdit, state.ToJsonString()));
    }
}
