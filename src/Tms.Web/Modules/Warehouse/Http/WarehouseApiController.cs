using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Shared;
using Tms.Warehouse;

namespace Tms.Web.Modules.Warehouse.Http;

/// <summary>
/// <code>
/// POST /api/stock/putaway              { product, quantity, location }  din recepție pe raft
/// POST /api/locations/{code}/block     { reason }                       raftul nu mai primește marfă
/// POST /api/locations/{code}/unblock
/// </code>
/// </summary>
[ApiController]
public sealed class WarehouseApiController(WarehouseService warehouse) : Controller
{
    [HttpPost("api/stock/putaway")]
    public async Task<IActionResult> PutawayAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body, CancellationToken cancellationToken)
    {
        var quantity = body?["quantity"];
        if (!quantity.IsNumeric)
        {
            return Refused("Scrie cantitatea ca număr.");
        }

        StockMove move;
        try
        {
            move = await warehouse.PutawayAsync(
                body?["product"].ReadString() ?? "",
                quantity.ReadDouble(),
                Texts.UpperAscii(Texts.Trim(body?["location"].ReadString() ?? "")),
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

    [HttpPost("api/locations/{code}/block")]
    public async Task<IActionResult> BlockAsync(string code, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body, CancellationToken cancellationToken)
    {
        try
        {
            var location = await warehouse.BlockAsync(code, body?["reason"].ReadString() ?? "", cancellationToken);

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
