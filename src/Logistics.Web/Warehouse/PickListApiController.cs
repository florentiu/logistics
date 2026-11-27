using Logistics.Domain.Warehouse;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// <c>GET /api/picks</c>: pagina Culegere: câte comenzi din ultimele zile n-au listă de culegere, câte liste
/// cu lipsuri se pot completa acum din stoc, listele de cules (cele mai vechi întâi, cu rândurile în ordinea
/// culegerii) și ce e cules și așteaptă încărcarea (în ordinea culegerii). Pașii sunt în
/// <see cref="PickingApiController"/>.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class PickListApiController(PickingService picking, IPickRepository picks, WarehouseService stock) : ControllerBase
{
    [HttpGet("api/picks")]
    [ProducesResponseType<PicksResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<PicksResponse> GetAsync(CancellationToken cancellationToken)
    {
        var pending = await picking.PendingAsync(cancellationToken).ConfigureAwait(false);
        var open = await picks.WithStatusAsync(PickStatus.Open, cancellationToken).ConfigureAwait(false);
        var picked = await picks.WithStatusAsync(PickStatus.Picked, cancellationToken).ConfigureAwait(false);
        HashSet<int> refillable = [.. (await picking.RefillableAsync(cancellationToken).ConfigureAwait(false)).Select(p => p.Id!.Value)];
        var plan = await stock.PlanAsync(cancellationToken).ConfigureAwait(false);

        return new PicksResponse(
            pending.Count,
            PickingService.HorizonDays,
            refillable.Count,
            [.. open.Select(pick => OpenPickEntry.From(pick, PickLines.InOrder(pick, plan), refillable.Contains(pick.Id!.Value)))],
            [.. picked.Select(PickedEntry.From)]);
    }
}

/// <summary>
/// Culegerea: câte comenzi din ultimele <c>HorizonDays</c> zile n-au listă (<c>Pending</c>), câte liste cu
/// lipsuri se pot completa acum din stoc (<c>Refill</c>), listele de cules și cele culese.
/// </summary>
public sealed record PicksResponse(int Pending, int HorizonDays, int Refill, IReadOnlyList<OpenPickEntry> Open, IReadOnlyList<PickedEntry> Picked);

/// <summary>
/// O listă de cules: comanda, clientul, când s-a făcut, versiunea (pozițiile rândurilor sunt ale ei: cu ea se
/// trimite ce s-a cules), dacă e în ordinea unui traseu ales, dacă lipsurile ei se pot completa acum din stoc,
/// câte rânduri n-au stoc și rândurile, în ordinea culegerii.
/// </summary>
public sealed record OpenPickEntry(
    int Id,
    string Order,
    string Client,
    DateTimeOffset CreatedAt,
    int Version,
    bool Routed,
    bool Refillable,
    int Missing,
    IReadOnlyList<PickLineEntry> Lines)
{
    public static OpenPickEntry From(Pick pick, IReadOnlyList<(PickLine Line, int Index)> route, bool refillable) => new(
        pick.Id!.Value,
        pick.OrderNumber,
        pick.Client,
        pick.CreatedAt,
        pick.Version,
        pick.Routed,
        refillable,
        pick.Lines.Count(line => line.IsMissing),
        [.. route.Select(entry => new PickLineEntry(entry.Index, entry.Line.Sku, entry.Line.Name, entry.Line.Unit, entry.Line.Quantity, entry.Line.Location))]);
}

/// <summary>Un rând de cules: poziția lui în listă, produsul, unitatea, cât și de pe ce raft (null: lipsă stoc).</summary>
public sealed record PickLineEntry(int Index, string Sku, string Name, string Unit, decimal Quantity, string? Location);

/// <summary>O comandă culeasă, care așteaptă încărcarea: când și cine a cules-o și dacă e cu lipsuri (incompletă).</summary>
public sealed record PickedEntry(int Id, string Order, string Client, DateTimeOffset? PickedAt, string Picker, bool Incomplete)
{
    public static PickedEntry From(Pick pick) => new(pick.Id!.Value, pick.OrderNumber, pick.Client, pick.PickedAt, pick.Picker, pick.IsShort);
}
