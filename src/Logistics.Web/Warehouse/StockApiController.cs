using Logistics.Domain.Warehouse;
using Logistics.Web.Search;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// <c>GET /api/stock?q=&amp;page=</c>: pagina Stoc, stocul adunat pe produse (în ordinea stocului), câte 50 pe
/// pagină, după căutare (cod, denumire sau raft, fără diacritice); o pagină de după ultima dă ultima pagină.
/// Pentru fiecare produs: totalul, ce așteaptă în recepție, ce e cules și așteaptă încărcarea, pe ce rafturi
/// e și cea mai apropiată expirare.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class StockApiController(IWarehouseRepository warehouse, TimeProvider clock) : ControllerBase
{
    [HttpGet("api/stock")]
    [ProducesResponseType<StockResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<StockResponse> GetAsync([FromQuery] string? q, [FromQuery] int page = 1, CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        // un produs are cel mult un rând pe locație (cheia unică din bază)
        List<StockProductEntry> products =
        [
            .. (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false)).GroupBy(i => i.ProductCode).Select(items => new StockProductEntry(
                items.Key,
                items.First().ProductName,
                items.First().Unit,
                items.Sum(i => i.Quantity),
                items.Where(i => i.Location == Location.ReceivingCode).Sum(i => i.Quantity),
                items.Where(i => i.Location == Location.DispatchCode).Sum(i => i.Quantity),
                [.. items.Where(i => i.Location is not (Location.ReceivingCode or Location.DispatchCode)).Select(i => new StockRack(i.Location, i.Quantity))],
                StockExpiry.Of(items.Min(i => i.Expires), today))),
        ];
        var needle = AppSearch.Normalize(q ?? "");
        List<StockProductEntry> found =
        [
            .. products.Where(p => needle.Length == 0
                || AppSearch.Normalize($"{p.Code} {p.Name} {string.Join(' ', p.Racks.Select(r => r.Code))}").Contains(needle, StringComparison.Ordinal)),
        ];
        var per = Pager.DefaultPerPage;
        var current = Math.Clamp(page, 1, Math.Max((found.Count + per - 1) / per, 1));

        return new StockResponse([.. found.Skip((current - 1) * per).Take(per)], found.Count, current, per, products.Count);
    }
}

/// <summary>O pagină din stoc: <c>Found</c> produse găsite din <c>Total</c>.</summary>
public sealed record StockResponse(IReadOnlyList<StockProductEntry> Products, int Found, int Page, int PerPage, int Total);

/// <summary>
/// Un produs din stoc: codul, numele, unitatea, totalul, cât așteaptă în recepție, cât e cules (în zona de
/// expediere), rafturile (în ordinea locațiilor) și cea mai apropiată expirare (null: nu expiră).
/// </summary>
public sealed record StockProductEntry(
    string Code,
    string Name,
    string Unit,
    decimal Total,
    decimal Receiving,
    decimal Dispatch,
    IReadOnlyList<StockRack> Racks,
    StockExpiry? Expiry);

/// <summary>Un raft al unui produs și cât e pe el.</summary>
public sealed record StockRack(string Code, decimal Quantity);

/// <summary>Cea mai apropiată expirare: „exp. 12.03.2027”, cu „expirat” sau „în 5 zile” când e cazul, și tonul (danger, warning, muted).</summary>
public sealed record StockExpiry(string Text, string Tone)
{
    public static StockExpiry? Of(DateOnly? expires, DateOnly today) => expires is { } date
        ? Lots.IsExpired(date, today) ? new($"exp. {Lots.Date(date)} · expirat", "danger")
            : Lots.IsSoon(date, today) ? new($"exp. {Lots.Date(date)} · {Days(date.DayNumber - today.DayNumber)}", "warning")
            : new($"exp. {Lots.Date(date)}", "muted")
        : null;

    private static string Days(int days) => days switch { 0 => "azi", 1 => "mâine", _ => $"în {days} zile" };
}
