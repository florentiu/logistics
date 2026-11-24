using System.Text.Json.Nodes;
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
/// </summary>
[ApiController]
public sealed class WarehouseApiController(WarehouseService warehouse) : Controller
{
    [HttpPost("api/stock/putaway")]
    public async Task<IActionResult> PutawayAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PutawayRequest? request, CancellationToken cancellationToken)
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

        return Json(new JsonObject
        {
            ["move"] = new JsonObject { ["product"] = move.ProductCode, ["quantity"] = move.Quantity, ["unit"] = move.Unit, ["to"] = move.To },
        });
    }

    [HttpPost("api/stock/relocate")]
    public async Task<IActionResult> RelocateAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RelocateRequest? request, CancellationToken cancellationToken)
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

        return Json(new JsonObject
        {
            ["move"] = new JsonObject { ["product"] = move.ProductCode, ["quantity"] = move.Quantity, ["unit"] = move.Unit, ["from"] = move.From, ["to"] = move.To },
        });
    }

    /// <summary>Raftul sugerat pentru un produs (fără <c>except</c>), cu loc pentru <c>quantity</c>; <c>room</c>: cât încape acolo (null: nu se știe).</summary>
    [HttpGet("api/stock/suggest")]
    public async Task<IActionResult> SuggestAsync([FromQuery] string? product, [FromQuery] string? except, [FromQuery] decimal? quantity, CancellationToken cancellationToken)
    {
        var place = await warehouse.PlaceAsync(product ?? "", quantity, except, cancellationToken);

        return Json(new JsonObject { ["location"] = place?.Location.Code, ["room"] = place?.Room is { } room ? Quantities.Normalized(room) : null });
    }

    [HttpPost("api/locations/{code}/block")]
    public async Task<IActionResult> BlockAsync(string code, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] BlockRequest? request, CancellationToken cancellationToken)
    {
        try
        {
            var location = await warehouse.BlockAsync(code, request?.Reason ?? "", cancellationToken);

            return Json(new JsonObject { ["location"] = new JsonObject { ["code"] = location.Code, ["blocked"] = location.BlockedReason } });
        }
        catch (InvalidStockMoveException exception)
        {
            return Refused(exception.Message);
        }
    }

    [HttpPost("api/locations/{code}/unblock")]
    public async Task<IActionResult> UnblockAsync(string code, CancellationToken cancellationToken)
    {
        try
        {
            var location = await warehouse.UnblockAsync(code, cancellationToken);

            return Json(new JsonObject { ["location"] = new JsonObject { ["code"] = location.Code, ["blocked"] = null } });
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
