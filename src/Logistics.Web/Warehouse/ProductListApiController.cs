using System.Text;
using Logistics.Domain.Warehouse.Products;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Web.Search;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Pagina Produse:
/// <code>
/// GET /api/products?q=&amp;missing=&amp;page=   fișele (și produsele din stoc fără fișă), după cod sau denumire și,
///                                       cu missing=true, doar cele fără măsuri; câte 50 pe pagină
/// GET /api/products.csv                 toate produsele ca CSV (pentru Excel sau ERP), de completat și de importat înapoi
/// </code>
/// Fișele se schimbă prin <see cref="ProductsApiController"/>.
/// </summary>
[ApiController]
public sealed class ProductListApiController(ProductService products, RotationPolicy rotation) : ControllerBase
{
    [HttpGet("api/products")]
    [Produces("application/json")]
    [ProducesResponseType<ProductsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ProductsResponse> GetAsync([FromQuery] string? q, [FromQuery] bool missing = false, [FromQuery] int page = 1, CancellationToken cancellationToken = default)
    {
        var all = await products.AllAsync(cancellationToken).ConfigureAwait(false);
        var standard = await rotation.DefaultAsync(cancellationToken).ConfigureAwait(false);
        var needle = AppSearch.Normalize(q ?? "");
        List<ProductEntry> found =
        [
            .. all.Where(entry => (!missing || !entry.Sheet.IsUseful)
                && (needle.Length == 0 || AppSearch.Normalize($"{entry.Sheet.Code} {entry.Sheet.Name}").Contains(needle, StringComparison.Ordinal))),
        ];
        var per = Pager.DefaultPerPage;
        var current = Math.Clamp(page, 1, Math.Max((found.Count + per - 1) / per, 1));

        return new ProductsResponse(
            [.. found.Skip((current - 1) * per).Take(per).Select(entry => ProductListEntry.From(entry, standard))],
            found.Count,
            current,
            per,
            all.Count,
            all.Count(entry => !entry.Sheet.IsUseful),
            RotationOption.Of(standard),
            [.. StockRotation.All.Select(RotationOption.Of)]);
    }

    /// <summary>Un fișier de descărcat, nu JSON: nu e în contractul aplicației React.</summary>
    [HttpGet("api/products.csv")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> CsvAsync(CancellationToken cancellationToken)
    {
        var csv = ProductCsv.Write((await products.AllAsync(cancellationToken).ConfigureAwait(false)).Select(entry => entry.Sheet));

        // cu BOM, ca Excel să citească diacriticele
        return File([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv)], "text/csv; charset=utf-8", "produse.csv");
    }
}

/// <summary>
/// O pagină din produse: <c>Found</c> găsite din <c>Total</c>, câte nu au măsuri, regula de rotație implicită
/// (din Setări) și toate regulile, de ales în fișă.
/// </summary>
public sealed record ProductsResponse(
    IReadOnlyList<ProductListEntry> Products,
    int Found,
    int Page,
    int PerPage,
    int Total,
    int Missing,
    RotationOption Default,
    IReadOnlyList<RotationOption> Rotations);

/// <summary>
/// Un produs: fișa, dacă are măsuri (bucățile pe palet), paletul plin („1.200 × 800 × 375 mm”; null: nu se
/// știe), regula de rotație (a fișei sau, fără ea, cea implicită) și cât e în stoc.
/// </summary>
public sealed record ProductListEntry(ProductSheetResponse Sheet, bool Useful, string? Size, RotationOption Rotation, bool OwnRotation, decimal InStock)
{
    public static ProductListEntry From(ProductEntry entry, RotationRule standard) => new(
        ProductSheetResponse.From(entry.Sheet),
        entry.Sheet.IsUseful,
        entry.Sheet.SizeText,
        RotationOption.Of(entry.Sheet.RotationRule ?? standard),
        entry.Sheet.RotationRule is not null,
        entry.InStock);
}

/// <summary>O regulă de rotație: cheia, numele, numele scurt („FEFO”) și ce face.</summary>
public sealed record RotationOption(string Key, string Title, string Label, string Description)
{
    public static RotationOption Of(RotationRule rule) => new(rule.Key, rule.Title, rule.Label, rule.Description);
}
