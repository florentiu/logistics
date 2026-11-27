using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Warehouse;

/// <summary>
/// <code>
/// POST /api/stock/putaway              { product, quantity, location }  din recepție pe raft
/// POST /api/stock/relocate             { product, quantity, from, to }  de pe un raft pe altul
/// GET  /api/stock/suggest?product=&amp;except=                         raftul sugerat (fără raftul except)
/// POST /api/locations/{code}/block     { reason }                       raftul nu mai primește marfă
/// POST /api/locations/{code}/unblock
/// </code>
/// Un pas refuzat e 422 (ProblemDetails, cu mesajul în <c>detail</c>). Ce e de depozitat e în
/// <see cref="PutawayListApiController"/>.
/// </summary>
[ApiController]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class WarehouseApiController(WarehouseService warehouse) : ControllerBase
{
    [HttpPost("api/stock/putaway")]
    [ProducesResponseType<PutawayMoveResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PutawayMoveResponse>> PutawayAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PutawayRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Quantity is not { } quantity)
        {
            return Refused("Scrie cantitatea ca număr.");
        }

        StockMove move;
        try
        {
            move = await warehouse.PutawayAsync(
                request.Product ?? "",
                quantity,
                (request.Location ?? "").Trim().ToUpperInvariant(),
                cancellationToken);
        }
        catch (InvalidStockMoveException exception)
        {
            return Refused(exception.Message);
        }

        return new PutawayMoveResponse(new PutawayMove(move.ProductCode, move.Quantity, move.Unit, move.To));
    }

    [HttpPost("api/stock/relocate")]
    [ProducesResponseType<RelocateMoveResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RelocateMoveResponse>> RelocateAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RelocateRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Quantity is not { } quantity)
        {
            return Refused("Scrie cantitatea ca număr.");
        }

        StockMove move;
        try
        {
            move = await warehouse.RelocateAsync(
                request.Product ?? "",
                quantity,
                (request.From ?? "").Trim().ToUpperInvariant(),
                (request.To ?? "").Trim().ToUpperInvariant(),
                cancellationToken);
        }
        catch (InvalidStockMoveException exception)
        {
            return Refused(exception.Message);
        }

        return new RelocateMoveResponse(new RelocateMove(move.ProductCode, move.Quantity, move.Unit, move.From, move.To));
    }

    /// <summary>Raftul sugerat pentru un produs (fără <c>except</c>), cu loc pentru <c>quantity</c>; <c>room</c>: cât încape acolo (null: nu se știe).</summary>
    [HttpGet("api/stock/suggest")]
    [ProducesResponseType<SuggestResponse>(StatusCodes.Status200OK)]
    public async Task<SuggestResponse> SuggestAsync([FromQuery] string? product, [FromQuery] string? except, [FromQuery] decimal? quantity, CancellationToken cancellationToken)
    {
        var place = await warehouse.PlaceAsync(product ?? "", quantity, except, cancellationToken);

        return new SuggestResponse(place?.Location.Code, place?.Room is { } room ? Quantities.Normalized(room) : null);
    }

    [HttpPost("api/locations/{code}/block")]
    [ProducesResponseType<LocationChangeResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<LocationChangeResponse>> BlockAsync(string code, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] BlockRequest? request, CancellationToken cancellationToken)
    {
        try
        {
            var location = await warehouse.BlockAsync(code, request?.Reason ?? "", cancellationToken);

            return new LocationChangeResponse(new LocationChange(location.Code, location.BlockedReason));
        }
        catch (InvalidStockMoveException exception)
        {
            return Refused(exception.Message);
        }
    }

    [HttpPost("api/locations/{code}/unblock")]
    [ProducesResponseType<LocationChangeResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<LocationChangeResponse>> UnblockAsync(string code, CancellationToken cancellationToken)
    {
        try
        {
            var location = await warehouse.UnblockAsync(code, cancellationToken);

            return new LocationChangeResponse(new LocationChange(location.Code, null));
        }
        catch (InvalidStockMoveException exception)
        {
            return Refused(exception.Message);
        }
    }

    private ObjectResult Refused(string error) => Problem(detail: error, statusCode: StatusCodes.Status422UnprocessableEntity);
}

/// <summary>Marfa de pus pe raft: produsul, cantitatea și locația (fără ea, cea propusă).</summary>
public sealed record PutawayRequest(string? Product, decimal? Quantity, string? Location);

/// <summary>Marfa de mutat: produsul, cantitatea, raftul de plecare și cel de sosire.</summary>
public sealed record RelocateRequest(string? Product, decimal? Quantity, string? From, string? To);

/// <summary>De ce se blochează locația.</summary>
public sealed record BlockRequest(string? Reason);

/// <summary>Marfa pusă pe raft.</summary>
public sealed record PutawayMoveResponse(PutawayMove Move);

/// <summary>Din recepție pe raft: produsul, cât, unitatea și raftul.</summary>
public sealed record PutawayMove(string Product, decimal Quantity, string Unit, string? To);

/// <summary>Marfa mutată.</summary>
public sealed record RelocateMoveResponse(RelocateMove Move);

/// <summary>De pe un raft pe altul: produsul, cât, unitatea, de unde și unde.</summary>
public sealed record RelocateMove(string Product, decimal Quantity, string Unit, string? From, string? To);

/// <summary>Raftul sugerat (null: niciunul) și cât încape acolo (null: nu se știe).</summary>
public sealed record SuggestResponse(string? Location, decimal? Room);

/// <summary>Locația, după blocare sau deblocare.</summary>
public sealed record LocationChangeResponse(LocationChange Location);

/// <summary>O locație: codul și motivul blocării (null: neblocată).</summary>
public sealed record LocationChange(string Code, string? Blocked);
