using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Web.Search;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// <c>GET /api/stock/putaway?q=&amp;page=</c>: pagina Depozitare, ce așteaptă în zona de recepție, cel mai
/// vechi întâi, câte 50 pe pagină, după căutare (cod sau denumire, fără diacritice), fiecare cu raftul
/// sugerat pentru toată cantitatea (sau, dacă nu încape nicăieri, unde încape cel mai mult) și rafturile în
/// care se poate pune. Depozitarea e <c>POST /api/stock/putaway</c> (<see cref="WarehouseApiController"/>).
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class PutawayListApiController(WarehouseService service, IWarehouseRepository warehouse) : ControllerBase
{
    [HttpGet("api/stock/putaway")]
    [ProducesResponseType<PutawayResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<PutawayResponse> GetAsync([FromQuery] string? q, [FromQuery] int page = 1, CancellationToken cancellationToken = default)
    {
        var waiting = await service.WaitingAsync(cancellationToken).ConfigureAwait(false);
        var needle = AppSearch.Normalize(q ?? "");
        List<StockItem> found =
        [
            .. waiting.Where(item => needle.Length == 0 || AppSearch.Normalize($"{item.ProductCode} {item.ProductName}").Contains(needle, StringComparison.Ordinal)),
        ];
        var per = Pager.DefaultPerPage;
        var current = Math.Clamp(page, 1, Math.Max((found.Count + per - 1) / per, 1));
        List<StockItem> shown = [.. found.Skip((current - 1) * per).Take(per)];
        // loc pentru toată cantitatea din recepție (sau, dacă nu încape nicăieri, cât mai mult)
        var places = await service.PlaceAllAsync(
            shown.GroupBy(item => item.ProductCode, StringComparer.Ordinal).ToDictionary(group => group.Key, group => (decimal?)group.Sum(item => item.Quantity), StringComparer.Ordinal),
            cancellationToken).ConfigureAwait(false);
        var racks = (await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false)).Where(l => l.IsRack && !l.IsBlocked).Select(l => l.Code);

        return new PutawayResponse(
            [.. shown.Select(item => PutawayEntry.From(item, places.GetValueOrDefault(item.ProductCode)))],
            found.Count,
            current,
            per,
            waiting.Count,
            [.. racks]);
    }
}

/// <summary>O pagină din ce e de depozitat: <c>Found</c> găsite din <c>Total</c> și rafturile neblocate.</summary>
public sealed record PutawayResponse(IReadOnlyList<PutawayEntry> Items, int Found, int Page, int PerPage, int Total, IReadOnlyList<string> Racks);

/// <summary>
/// Marfă de depozitat: produsul, unitatea, cât așteaptă, de când, când expiră (null: nu expiră), raftul
/// sugerat (null: niciun raft liber) și, dacă acolo nu încape tot, cât încape (<c>Room</c>; null: încape tot).
/// </summary>
public sealed record PutawayEntry(string ProductCode, string ProductName, string Unit, decimal Quantity, DateTimeOffset Since, DateOnly? Expires, string? Suggested, decimal? Room)
{
    public static PutawayEntry From(StockItem item, Placement? place) => new(
        item.ProductCode,
        item.ProductName,
        item.Unit,
        item.Quantity,
        item.Since,
        item.Expires,
        place?.Location.Code,
        place?.Room is { } room && room < item.Quantity ? Quantities.Normalized(room) : null);
}
