using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Counts;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Domain.Warehouse.Products;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Web.Accounts;
using Logistics.Web.Http;
using Logistics.Web.Shell;
using Logistics.Web.Search;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Paginile Depozit: stocul pe produse, depozitarea, culegerea, locațiile și mișcările, randate pe
/// server (<c>Assets/pages/warehouse.js</c> face pașii prin <see cref="WarehouseApiController"/> și
/// <see cref="PickingApiController"/>).
/// </summary>
public sealed class WarehousePagesController(IWarehouseRepository warehouse, TimeProvider clock) : Controller
{
    /// <summary>
    /// Stocul pe produse (<c>?q=</c> cod, denumire sau locație; <c>?page=</c>): totalul, ce așteaptă în
    /// recepție, ce e cules și pe ce rafturi.
    /// </summary>
    [HttpGet("warehouse")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Stoc";

        return View("~/Views/Warehouse/Index.cshtml", StockPage.Of(await warehouse.StockAsync(cancellationToken).ConfigureAwait(false), (q ?? "").Trim(), Today(), Request));
    }

    /// <summary>
    /// Produsele și fișele lor (laturile, greutatea, bucățile pe palet), pentru capacitatea
    /// locațiilor: <c>?q=</c> cod sau denumire, <c>?missing=1</c> doar cele fără măsuri, <c>?page=</c>.
    /// </summary>
    [HttpGet("warehouse/products")]
    public async Task<IActionResult> ProductsAsync([FromServices] ProductService products, [FromServices] RotationPolicy rotation, [FromQuery] string? q, [FromQuery] string? missing, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Produse";

        return View("~/Views/Warehouse/Products.cshtml", ProductsPage.Of(await products.AllAsync(cancellationToken).ConfigureAwait(false), (q ?? "").Trim(), missing == "1", Request) with
        {
            Default = await rotation.DefaultAsync(cancellationToken).ConfigureAwait(false),
        });
    }

    /// <summary>Toate produsele ca CSV (pentru Excel sau ERP), de completat și de importat înapoi.</summary>
    [HttpGet("warehouse/products.csv")]
    public async Task<IActionResult> ProductsCsvAsync([FromServices] ProductService products, CancellationToken cancellationToken)
    {
        var csv = ProductCsv.Write((await products.AllAsync(cancellationToken).ConfigureAwait(false)).Select(entry => entry.Sheet));

        // cu BOM, ca Excel să citească diacriticele
        return File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv; charset=utf-8", "produse.csv");
    }

    /// <summary>Ce așteaptă în recepție, filtrat după cod sau produs (<c>?q=</c>), pe pagini (<c>?page=</c>), cu raftul sugerat.</summary>
    [HttpGet("warehouse/putaway")]
    public async Task<IActionResult> PutawayAsync([FromServices] WarehouseService service, [FromQuery] string? q, CancellationToken cancellationToken)
    {
        var waiting = await service.WaitingAsync(cancellationToken).ConfigureAwait(false);
        var query = (q ?? "").Trim();
        var needle = AppSearch.Normalize(query);
        IReadOnlyList<StockItem> found = needle.Length == 0
            ? waiting
            : [.. waiting.Where(item => AppSearch.Normalize($"{item.ProductCode} {item.ProductName}").Contains(needle, StringComparison.Ordinal))];
        var pager = Pager.For(Request, found.Count);
        var shown = pager.OnPage(found);
        // loc pentru toată cantitatea din recepție (sau, dacă nu încape nicăieri, cât mai mult)
        var places = await service.PlaceAllAsync(
            shown.GroupBy(item => item.ProductCode, StringComparer.Ordinal).ToDictionary(group => group.Key, group => (decimal?)group.Sum(item => item.Quantity), StringComparer.Ordinal),
            cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Location> racks = [.. (await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false)).Where(l => l.IsRack && !l.IsBlocked)];

        ViewData["Title"] = "Depozitare";

        return View("~/Views/Warehouse/Putaway.cshtml", new PutawayPage(shown, places, racks, waiting.Count, query, pager));
    }

    /// <summary>Culegerea: comenzile fără listă, listele de cules și ce e cules și așteaptă încărcarea.</summary>
    [HttpGet("warehouse/picking")]
    public async Task<IActionResult> PickingAsync([FromServices] PickingService picking, [FromServices] IPickRepository picks, [FromServices] WarehouseService stock, CancellationToken cancellationToken)
    {
        var page = new PickingPage(
            await picking.PendingAsync(cancellationToken).ConfigureAwait(false),
            await picks.WithStatusAsync(PickStatus.Open, cancellationToken).ConfigureAwait(false),
            await picks.WithStatusAsync(PickStatus.Picked, cancellationToken).ConfigureAwait(false),
            [.. (await picking.RefillableAsync(cancellationToken).ConfigureAwait(false)).Select(p => p.Id!.Value)],
            await stock.PlanAsync(cancellationToken).ConfigureAwait(false));

        ViewData["Title"] = "Culegere";

        return View("~/Views/Warehouse/Picking.cshtml", page);
    }

    /// <summary>
    /// Rafturile, pe rânduri, cu ce e în fiecare și care sunt blocate (<c>?q=</c> cod sau produs);
    /// cu <c>?view=3d</c>, depozitul desenat după configurația publicată (sau cea de pornire), cu
    /// stocul pe el și rezultatele căutării scoase în evidență. În 3D se poate simula culegerea unei
    /// liste (<c>?pick=</c> id-ul ei): traseul stivuitorului, desenat și cronometrat.
    /// </summary>
    [HttpGet("warehouse/locations")]
    public async Task<IActionResult> LocationsAsync(
        [FromServices] LayoutService layouts,
        [FromServices] WarehouseService service,
        [FromServices] IPickRepository picks,
        [FromQuery] string? q,
        [FromQuery] string? view,
        [FromQuery] int? pick,
        CancellationToken cancellationToken)
    {
        var locations = await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false);
        var stock = await warehouse.StockAsync(cancellationToken).ConfigureAwait(false);
        var published = await layouts.PublishedAsync(cancellationToken).ConfigureAwait(false);
        var fills = await service.FillAsync(cancellationToken).ConfigureAwait(false);
        var page = LocationsPage.Of(locations, stock, (q ?? "").Trim()).WithLayout(published?.Layout, fills)
            .WithLots(await warehouse.LotsAsync(cancellationToken).ConfigureAwait(false), Today());
        if (view == "3d")
        {
            var layout = published?.Layout ?? await layouts.CurrentAsync(cancellationToken).ConfigureAwait(false);
            var now = clock.GetLocalNow();
            var activity = await warehouse.PicksFromAsync(now.AddDays(-LocationsScene.ActivityDays), now, cancellationToken).ConfigureAwait(false);
            var picking = new PickSimulation(
                await picks.WithStatusAsync(PickStatus.Open, cancellationToken).ConfigureAwait(false),
                pick is { } id ? await picks.FindAsync(id, cancellationToken).ConfigureAwait(false) : null,
                await service.PlanAsync(cancellationToken).ConfigureAwait(false));
            page = page.In3d(layout, published?.Number, locations, stock, activity, fills, picking);
        }

        ViewData["Title"] = "Locații";

        return View("~/Views/Warehouse/Locations.cshtml", page);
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

    /// <summary>
    /// Etichetele locațiilor, de printat: <c>?codes=A-01-1,A-01-2</c>, <c>?rows=A,B</c>, <c>?q=</c> (ca
    /// în Locații: codul raftului sau produsul) sau, fără niciuna, toate. <c>?format=a4</c> (24 pe o
    /// foaie A4, 70 × 37 mm, implicit), <c>roll</c> (o etichetă de 100 × 50 mm pe pagină, pentru
    /// imprimanta de etichete) sau <c>rows</c> (o plăcuță A4 pe rând, pentru capătul raftului).
    /// </summary>
    [HttpGet("warehouse/labels")]
    public async Task<IActionResult> LabelsAsync(
        [FromServices] LocationLabels labels,
        [FromQuery] string? codes,
        [FromQuery] string? rows,
        [FromQuery] string? q,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        static string[] List(string? value) => (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var query = (q ?? "").Trim();
        var wanted = List(codes);
        if (query.Length > 0)
        {
            // aceeași căutare ca pagina Locații
            var found = LocationsPage.Of(
                await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false),
                await warehouse.StockAsync(cancellationToken).ConfigureAwait(false),
                query).Results;
            wanted = [.. wanted, .. found.Select(location => location.Code)];
            if (wanted.Length == 0)
            {
                return this.ErrorView(StatusCodes.Status404NotFound, $"Nicio locație pentru „{query}”.");
            }
        }
        var chosen = format is "roll" or "rows" ? format : "a4";
        var page = chosen == "rows"
            ? LocationLabelsPage.ForRows(await labels.RowsAsync(List(rows), cancellationToken).ConfigureAwait(false), Request)
            : LocationLabelsPage.Of(await labels.ForAsync(wanted, List(rows), cancellationToken).ConfigureAwait(false), chosen, Request);

        return View("~/Views/Warehouse/Labels.cshtml", page);
    }

    /// <summary>Inventarele: cele în lucru (cu cât s-a numărat), ultimele închise sau anulate și rândurile de ales pentru unul nou.</summary>
    [HttpGet("warehouse/locations/counts")]
    public async Task<IActionResult> CountsAsync([FromServices] StockCountService counts, CancellationToken cancellationToken)
    {
        var page = CountsPage.Of(
            await counts.OpenAsync(cancellationToken).ConfigureAwait(false),
            await counts.RecentAsync(10, cancellationToken).ConfigureAwait(false),
            await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false));

        ViewData["Title"] = "Inventar";

        return View("~/Views/Warehouse/Counts.cshtml", page);
    }

    /// <summary>Foaia unui inventar: rafturile în ordinea drumului, de numărat unul câte unul (<c>Assets/pages/counts.js</c>).</summary>
    [HttpGet("warehouse/locations/counts/{id:int}")]
    public async Task<IActionResult> CountAsync([FromServices] StockCountService counts, int id, CancellationToken cancellationToken)
    {
        if (await counts.FindAsync(id, cancellationToken).ConfigureAwait(false) is not { } count)
        {
            return this.ErrorView(StatusCodes.Status404NotFound, "Nu există inventarul.");
        }

        ViewData["Title"] = $"Inventar {count.Number}";

        return View("~/Views/Warehouse/Count.cshtml", new CountSheetPage(count, CountJson.Count(count).ToJsonString()));
    }

    /// <summary>Registrul de stoc al unei zile, filtrat după produs, locație, document sau tip, pe pagini (<c>?page=</c>).</summary>
    [HttpGet("warehouse/moves")]
    public async Task<IActionResult> MovesAsync([FromQuery] string? q, [FromQuery] string? kind, CancellationToken cancellationToken)
    {
        var day = Request.DayOrToday(clock);
        var moves = await warehouse.MovesOnAsync(day, cancellationToken).ConfigureAwait(false);

        ViewData["Title"] = "Mișcări";

        return View("~/Views/Warehouse/Moves.cshtml", MovesPage.Of(moves, day, MoveKind.TryFrom(kind ?? ""), (q ?? "").Trim(), Request));
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
}
