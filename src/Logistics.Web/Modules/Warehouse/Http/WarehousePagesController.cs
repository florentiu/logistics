using Logistics.Warehouse;
using Logistics.Web.Infrastructure;
using Logistics.Web.Search;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Modules.Warehouse.Http;

/// <summary>
/// Paginile Depozit: stocul pe produse, depozitarea, culegerea, locațiile și mișcările, randate pe
/// server (<c>Assets/pages/warehouse.js</c> face pașii prin <see cref="WarehouseApiController"/> și
/// <see cref="PickingApiController"/>).
/// </summary>
public sealed class WarehousePagesController(IWarehouseRepository warehouse, TimeProvider clock) : Controller
{
    /// <summary>Stocul pe produse (<c>?q=</c> cod, denumire sau locație): totalul, ce așteaptă în recepție, ce e cules și pe ce rafturi.</summary>
    [HttpGet("warehouse")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Stoc";

        return View("~/Modules/Warehouse/Views/Index.cshtml", StockPage.Of(await warehouse.StockAsync(cancellationToken).ConfigureAwait(false), (q ?? "").Trim()));
    }

    /// <summary>Ce așteaptă în recepție, filtrat după cod sau produs (<c>?q=</c>), cu raftul sugerat.</summary>
    [HttpGet("warehouse/putaway")]
    public async Task<IActionResult> PutawayAsync([FromServices] WarehouseService service, [FromQuery] string? q, CancellationToken cancellationToken)
    {
        var waiting = await service.WaitingAsync(cancellationToken).ConfigureAwait(false);
        var query = (q ?? "").Trim();
        var needle = AppSearch.Normalize(query);
        IReadOnlyList<StockItem> shown = needle.Length == 0
            ? waiting
            : [.. waiting.Where(item => AppSearch.Normalize($"{item.ProductCode} {item.ProductName}").Contains(needle, StringComparison.Ordinal))];
        var suggestions = new Dictionary<string, string?>();
        foreach (var item in shown)
        {
            suggestions[item.ProductCode] = (await service.SuggestAsync(item.ProductCode, cancellationToken).ConfigureAwait(false))?.Code;
        }
        IReadOnlyList<Location> racks = [.. (await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false)).Where(l => l.IsRack && !l.IsBlocked)];

        ViewData["Title"] = "Depozitare";

        return View("~/Modules/Warehouse/Views/Putaway.cshtml", new PutawayPage(shown, suggestions, racks, waiting.Count, query));
    }

    /// <summary>Culegerea: comenzile fără listă, listele de cules și ce e cules și așteaptă încărcarea.</summary>
    [HttpGet("warehouse/picking")]
    public async Task<IActionResult> PickingAsync([FromServices] PickingService picking, [FromServices] IPickRepository picks, CancellationToken cancellationToken)
    {
        var page = new PickingPage(
            await picking.PendingAsync(cancellationToken).ConfigureAwait(false),
            await picks.WithStatusAsync(PickStatus.Open, cancellationToken).ConfigureAwait(false),
            await picks.WithStatusAsync(PickStatus.Picked, cancellationToken).ConfigureAwait(false),
            [.. (await picking.RefillableAsync(cancellationToken).ConfigureAwait(false)).Select(p => p.Id!.Value)]);

        ViewData["Title"] = "Culegere";

        return View("~/Modules/Warehouse/Views/Picking.cshtml", page);
    }

    /// <summary>Rafturile, pe rânduri, cu ce e în fiecare și care sunt blocate (<c>?q=</c> cod sau produs).</summary>
    [HttpGet("warehouse/locations")]
    public async Task<IActionResult> LocationsAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var page = LocationsPage.Of(
            await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false),
            await warehouse.StockAsync(cancellationToken).ConfigureAwait(false),
            (q ?? "").Trim());

        ViewData["Title"] = "Locații";

        return View("~/Modules/Warehouse/Views/Locations.cshtml", page);
    }

    /// <summary>Registrul de stoc al unei zile, filtrat după produs, locație, document sau tip.</summary>
    [HttpGet("warehouse/moves")]
    public async Task<IActionResult> MovesAsync([FromQuery] string? q, [FromQuery] string? kind, CancellationToken cancellationToken)
    {
        var day = Request.DayOrToday(clock);
        var moves = await warehouse.MovesOnAsync(day, cancellationToken).ConfigureAwait(false);

        ViewData["Title"] = "Mișcări";

        return View("~/Modules/Warehouse/Views/Moves.cshtml", MovesPage.Of(moves, day, MoveKind.TryFrom(kind ?? ""), (q ?? "").Trim()));
    }
}
