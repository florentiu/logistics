using System.Globalization;
using Logistics.Domain.Warehouse;
using Logistics.Web.Search;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// <c>GET /api/warehouse/moves?date=&amp;kind=&amp;q=&amp;page=</c>: registrul de stoc al zilei (fără zi,
/// azi), cele mai noi întâi, câte <see cref="Pager.DefaultPerPage"/> pe pagină, după tipul mișcării și
/// căutare (produs, locație, document sau lot, fără diacritice, spații și cratime); o pagină de după
/// ultima dă ultima pagină. Câte mișcări are ziua și câte s-au găsit; tipurile, pentru filtru.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class MovesApiController(IWarehouseRepository warehouse, TimeProvider clock) : ControllerBase
{
    [HttpGet("api/warehouse/moves")]
    [ProducesResponseType<MovesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<MovesResponse> GetAsync(
        [FromQuery] DateOnly? date,
        [FromQuery] string? kind,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var day = date ?? DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var moves = await warehouse.MovesOnAsync(day, cancellationToken).ConfigureAwait(false);
        var type = MoveKind.TryFrom(kind ?? "");
        var needle = AppSearch.Normalize((q ?? "").Trim());
        List<StockMove> found =
        [
            .. moves.Where(move => (type is null || move.Kind == type)
                && (needle.Length == 0 || AppSearch.Normalize($"{move.ProductCode} {move.ProductName} {move.From} {move.To} {move.Reference} {move.Batch}")
                    .Contains(needle, StringComparison.Ordinal))),
        ];
        var perPage = Pager.DefaultPerPage;
        var current = Math.Clamp(page, 1, Math.Max((found.Count + perPage - 1) / perPage, 1));

        return new MovesResponse(
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            [.. found.Skip((current - 1) * perPage).Take(perPage).Select(MoveEntry.From)],
            moves.Count,
            found.Count,
            current,
            perPage,
            [.. Enum.GetValues<MoveKind>().Select(each => new MoveKindOption(each.Value, each.Title))]);
    }
}

/// <summary>O pagină din registrul zilei (<c>date</c>, yyyy-MM-dd): câte mișcări are ziua, câte s-au găsit, tipurile.</summary>
public sealed record MovesResponse(
    string Date,
    IReadOnlyList<MoveEntry> Moves,
    int Total,
    int Found,
    int Page,
    int PerPage,
    IReadOnlyList<MoveKindOption> Kinds);

/// <summary>
/// O mișcare: când, ce fel (cheia și numele), produsul și lotul lui, cantitatea, traseul („Recepție →
/// A-01-1”), documentul și cine a făcut-o.
/// </summary>
public sealed record MoveEntry(
    DateTimeOffset At,
    string Kind,
    string KindTitle,
    string ProductCode,
    string ProductName,
    string Lot,
    decimal Quantity,
    string Unit,
    string Route,
    string Reference,
    string User)
{
    public static MoveEntry From(StockMove move) => new(
        move.At,
        move.Kind.Value,
        move.Kind.Title,
        move.ProductCode,
        move.ProductName,
        move.HasLot ? Lots.Title(move.Batch, move.Expires) : "",
        move.Quantity,
        move.Unit,
        RouteOf(move),
        move.Reference,
        move.UserName);

    // la inventar, ce lipsește nu pleacă undeva și ce e în plus nu vine de undeva
    private static string RouteOf(StockMove move) => move.Kind == MoveKind.Adjust
        ? (move.To is null ? $"{move.From} → lipsă la inventar" : $"găsit în plus → {move.To}")
        : $"{(move.From is null ? "Exterior" : Location.TitleOf(move.From))} → {Location.TitleOf(move.To)}";
}

/// <summary>Un tip de mișcare din filtru: cheia (<c>?kind=</c>) și numele.</summary>
public sealed record MoveKindOption(string Value, string Title);
