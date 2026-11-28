using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// <code>
/// GET /api/warehouse/locations?q=                       harta: rafturile pe rânduri, cu ce e în fiecare
/// GET /api/warehouse/labels?codes=&amp;rows=&amp;q=             etichetele de tipărit (fără niciuna: toate)
/// GET /api/warehouse/labels/rows?rows=                  plăcuțele rândurilor (fără: toate)
/// </code>
/// <c>codes</c> și <c>rows</c> sunt liste despărțite prin virgulă; <c>q</c> caută ca pe hartă (<see cref="LocationSearch"/>).
/// Blocarea unei locații și mutarea mărfii sunt în <see cref="WarehouseApiController"/>.
/// </summary>
[ApiController]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class LocationsApiController(IWarehouseRepository warehouse, LocationLabels labels) : ControllerBase
{
    [HttpGet("api/warehouse/locations")]
    [ProducesResponseType<LocationsResponse>(StatusCodes.Status200OK)]
    public async Task<LocationsResponse> GetAsync(
        [FromServices] WarehouseService service,
        [FromServices] LayoutService layouts,
        [FromServices] TimeProvider clock,
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        var query = (q ?? "").Trim();
        var locations = await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false);
        var stock = (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false)).ToLookup(item => item.Location, StringComparer.Ordinal);
        var lots = (await warehouse.LotsAsync(cancellationToken).ConfigureAwait(false)).ToLookup(lot => lot.Location, StringComparer.Ordinal);
        var fills = await service.FillAsync(cancellationToken).ConfigureAwait(false);
        // felul fiecărui rând, din configurația publicată
        var published = await layouts.PublishedAsync(cancellationToken).ConfigureAwait(false);
        var racks = (published?.Layout.Racks ?? []).GroupBy(rack => rack.Row, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var search = new LocationSearch(query, stock);
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        LocationCell Cell(Location location) =>
            LocationCell.Of(location, [.. stock[location.Code]], [.. lots[location.Code]], fills.GetValueOrDefault(location.Code), search, today);

        return new LocationsResponse(
            query,
            locations.Count(location => location.IsBlocked),
            [.. locations.Where(location => location.IsRack).GroupBy(location => location.Row, StringComparer.Ordinal).Select(row => Row(row, racks.GetValueOrDefault(row.Key), Cell))],
            search.IsSearching ? [.. search.Racks(locations).Select(Cell)] : []);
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

    /// <summary>
    /// Un rând de pe hartă: coloanele în ordinea locațiilor, nivelurile de sus în jos (și cele prezente doar în unele
    /// coloane), iar pe fiecare nivel locația din fiecare coloană.
    /// </summary>
    private static RackRowEntry Row(IGrouping<string, Location> row, Rack? rack, Func<Location, LocationCell> cell)
    {
        var columns = row.Select(location => location.Column).Distinct().ToList();
        var at = row.ToDictionary(location => (location.Column, location.Level));

        return new RackRowEntry(
            row.Key,
            rack?.Type,
            rack?.TypeTitle,
            columns.Count,
            [
                .. row.Select(location => location.Level).Distinct().OrderDescending().Select(level => new RackLevelEntry(
                    level,
                    [.. columns.Select(column => at.TryGetValue((column, level), out var location) ? cell(location) : null)])),
            ]);
    }

    private static string[] List(string? value) => (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
