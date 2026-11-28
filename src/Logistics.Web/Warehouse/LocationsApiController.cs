using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// <code>
/// GET /api/warehouse/locations?q=                       harta: rafturile pe rânduri, cu ce e în fiecare
/// GET /api/warehouse/scene?q=                           depozitul în 3D: configurația, cu stocul pe ea
/// GET /api/warehouse/labels?codes=&amp;rows=&amp;q=             etichetele de tipărit (fără niciuna: toate)
/// GET /api/warehouse/labels/rows?rows=                  plăcuțele rândurilor (fără: toate)
/// </code>
/// <c>codes</c> și <c>rows</c> sunt liste despărțite prin virgulă; <c>q</c> caută ca pe hartă (<see cref="LocationSearch"/>).
/// Blocarea unei locații și mutarea mărfii sunt în <see cref="WarehouseApiController"/>.
/// </summary>
[ApiController]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class LocationsApiController(
    IWarehouseRepository warehouse,
    WarehouseService service,
    LayoutService layouts,
    LocationLabels labels,
    TimeProvider clock) : ControllerBase
{
    /// <summary>Culegerile din 3D (stratul „Activitate”) se numără pe atâtea zile în urmă.</summary>
    public const int ActivityDays = 30;

    [HttpGet("api/warehouse/locations")]
    [ProducesResponseType<LocationsResponse>(StatusCodes.Status200OK)]
    public async Task<LocationsResponse> GetAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var query = (q ?? "").Trim();
        var locations = await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false);
        var stock = await StockAsync(cancellationToken).ConfigureAwait(false);
        // felul fiecărui rând, din configurația publicată
        var published = await layouts.PublishedAsync(cancellationToken).ConfigureAwait(false);
        var racks = (published?.Layout.Racks ?? []).GroupBy(rack => rack.Row, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var search = new LocationSearch(query, stock.Items);

        return new LocationsResponse(
            query,
            locations.Count(location => location.IsBlocked),
            [.. locations.Where(location => location.IsRack).GroupBy(location => location.Row, StringComparer.Ordinal).Select(row => Row(row, racks.GetValueOrDefault(row.Key), location => stock.Cell(location, search)))],
            search.IsSearching ? [.. search.Racks(locations).Select(location => stock.Cell(location, search))] : []);
    }

    [HttpGet("api/warehouse/scene")]
    [ProducesResponseType<WarehouseSceneResponse>(StatusCodes.Status200OK)]
    public async Task<WarehouseSceneResponse> SceneAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var query = (q ?? "").Trim();
        var locations = await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false);
        var stock = await StockAsync(cancellationToken).ConfigureAwait(false);
        var published = await layouts.PublishedAsync(cancellationToken).ConfigureAwait(false);
        var layout = published?.Layout ?? await layouts.CurrentAsync(cancellationToken).ConfigureAwait(false);
        var rows = layout.Racks.GroupBy(rack => rack.Row, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var onPlan = LayoutLocations.Of(layout).Select(location => location.Code).ToHashSet(StringComparer.Ordinal);
        var racks = locations.Where(location => location.IsRack).ToList();
        var search = new LocationSearch(query, stock.Items);
        var now = clock.GetLocalNow();

        // clasa mărfii (după regulile claselor); fără marfă de vreo clasă, a rândului (sau a nivelului)
        string? ClassOf(Location location) =>
            stock.Items[location.Code].Select(item => layout.StorageClasses.FirstOrDefault(c => c.Matches(item.ProductCode))).FirstOrDefault(c => c is not null)?.Id
            ?? (rows.TryGetValue(location.Row, out var rack) ? rack.ClassOf(location.Level) : null);

        return new WarehouseSceneResponse(
            query,
            layout,
            published?.Number,
            [.. racks.Select(location => new SceneLocation(stock.Cell(location, search), ClassOf(location)))],
            [.. racks.Where(location => !onPlan.Contains(location.Code)).Select(location => location.Code)],
            new SceneAreas(stock.Items[Location.ReceivingCode].Count(), stock.Items[Location.DispatchCode].Count()),
            search.IsSearching ? [.. search.Racks(locations).Select(location => location.Code)] : null,
            await warehouse.PicksFromAsync(now.AddDays(-ActivityDays), now, cancellationToken).ConfigureAwait(false),
            ActivityDays);
    }

    [HttpGet("api/warehouse/labels")]
    [ProducesResponseType<LocationLabelsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LocationLabelsResponse>> LabelsAsync([FromQuery] string? codes, [FromQuery] string? rows, [FromQuery] string? q, CancellationToken cancellationToken)
    {
        var query = (q ?? "").Trim();
        var wanted = List(codes);
        if (query.Length > 0)
        {
            var search = new LocationSearch(query, (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false)).ToLookup(item => item.Location, StringComparer.Ordinal));
            wanted = [.. wanted, .. search.Racks(await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false)).Select(location => location.Code)];
            if (wanted.Length == 0)
            {
                return Problem(detail: $"Nicio locație pentru „{query}”.", statusCode: StatusCodes.Status404NotFound);
            }
        }

        return new LocationLabelsResponse([.. (await labels.ForAsync(wanted, List(rows), cancellationToken).ConfigureAwait(false)).Select(LocationLabelEntry.From)]);
    }

    [HttpGet("api/warehouse/labels/rows")]
    [ProducesResponseType<RowSignsResponse>(StatusCodes.Status200OK)]
    public async Task<RowSignsResponse> RowSignsAsync([FromQuery] string? rows, CancellationToken cancellationToken) =>
        new([.. (await labels.RowsAsync(List(rows), cancellationToken).ConfigureAwait(false)).Select(RowSignEntry.From)]);

    private async Task<LocationStock> StockAsync(CancellationToken cancellationToken) => new(
        (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false)).ToLookup(item => item.Location, StringComparer.Ordinal),
        (await warehouse.LotsAsync(cancellationToken).ConfigureAwait(false)).ToLookup(lot => lot.Location, StringComparer.Ordinal),
        await service.FillAsync(cancellationToken).ConfigureAwait(false),
        DateOnly.FromDateTime(clock.GetLocalNow().DateTime));

    /// <summary>
    /// Un rând de pe hartă: coloanele în ordinea locațiilor, nivelurile de sus în jos (și cele prezente doar în unele
    /// coloane), iar pe fiecare nivel locațiile lui, în ordinea coloanelor.
    /// </summary>
    private static RackRowEntry Row(IGrouping<string, Location> row, Rack? rack, Func<Location, LocationCell> cell)
    {
        List<int> columns = [.. row.Select(location => location.Column).Distinct()];

        return new RackRowEntry(
            row.Key,
            rack?.Type,
            rack?.TypeTitle,
            columns,
            [
                .. row.Select(location => location.Level).Distinct().OrderDescending().Select(level => new RackLevelEntry(
                    level,
                    [.. row.Where(location => location.Level == level).OrderBy(location => columns.IndexOf(location.Column)).Select(cell)])),
            ]);
    }

    private static string[] List(string? value) => (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// Ce e pe locații, pentru harta și scena 3D: stocul și loturile (după locație), ocuparea și ziua de azi (marfa
    /// expirată).
    /// </summary>
    private sealed record LocationStock(ILookup<string, StockItem> Items, ILookup<string, StockLot> Lots, IReadOnlyDictionary<string, LocationFill> Fills, DateOnly Today)
    {
        public LocationCell Cell(Location location, LocationSearch search) =>
            LocationCell.Of(location, [.. Items[location.Code]], [.. Lots[location.Code]], Fills.GetValueOrDefault(location.Code), search, Today);
    }
}
