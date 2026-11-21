using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Shared;
using Tms.Warehouse;

namespace Tms.Web.Modules.Warehouse.Http;

/// <summary>
/// <code>
/// POST /api/picks/prepare                                        listele pentru toate comenzile fără listă
/// POST /api/picks/refill                                         completează din stoc toate listele cu lipsuri
/// POST /api/picks/{id}/refill                                    completează din stoc lipsurile unei liste
/// POST /api/picks/{id}/pick   { picked: { poziție: cantitate },   s-a cules (de pe raft în zona de expediere)
///                               version }
/// POST /api/picks/{id}/load                                      s-a încărcat (marfa iese din depozit)
/// </code>
/// La culegere, <c>version</c> e versiunea listei pe care a văzut-o pagina (pozițiile sunt ale
/// ei): dacă lista s-a schimbat între timp, răspunsul e 409 (<see cref="Web.Infrastructure.ConcurrentChangeFilter"/>).
/// </summary>
public sealed class PickingApiController(PickingService picking) : Controller
{
    [HttpPost("api/picks/prepare")]
    public async Task<IActionResult> PrepareAsync(CancellationToken cancellationToken) =>
        Json(new JsonObject { ["prepared"] = await picking.PrepareAllAsync(cancellationToken) });

    [HttpPost("api/picks/refill")]
    public async Task<IActionResult> RefillAllAsync(CancellationToken cancellationToken) =>
        Json(new JsonObject { ["refilled"] = await picking.RefillAllAsync(cancellationToken) });

    [HttpPost("api/picks/{id:int}/refill")]
    public Task<IActionResult> RefillAsync(int id, CancellationToken cancellationToken) =>
        AttemptAsync(() => picking.RefillAsync(id, cancellationToken));

    [HttpPost("api/picks/{id:int}/pick")]
    public async Task<IActionResult> PickAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body, CancellationToken cancellationToken)
    {
        var picked = new Dictionary<int, double>();
        IEnumerable<KeyValuePair<string, JsonNode?>> given = (body as JsonObject)?["picked"] switch
        {
            JsonObject byPosition => byPosition,
            JsonArray list => list.Select((quantity, i) => KeyValuePair.Create(i.ToString(CultureInfo.InvariantCulture), quantity)),
            _ => [],
        };
        foreach (var (position, quantity) in given)
        {
            if (!quantity.IsNumeric)
            {
                return new JsonResult(new { error = "Scrie cantitățile ca numere." }) { StatusCode = StatusCodes.Status422UnprocessableEntity };
            }
            // ca (int) din PHP: o poziție care nu e număr e 0
            picked[int.TryParse(position, NumberStyles.Integer, CultureInfo.InvariantCulture, out var at) ? at : 0] = quantity.ReadDouble();
        }
        int? seen = null;
        if ((body as JsonObject)?["version"] is { } version)
        {
            if (version is not JsonValue value || !value.TryGetValue(out int number))
            {
                return new JsonResult(new { error = "Versiunea listei trebuie să fie un număr întreg." }) { StatusCode = StatusCodes.Status422UnprocessableEntity };
            }
            seen = number;
        }

        return await AttemptAsync(() => picking.PickAsync(id, picked, seen, cancellationToken));
    }

    [HttpPost("api/picks/{id:int}/load")]
    public Task<IActionResult> LoadAsync(int id, CancellationToken cancellationToken) =>
        AttemptAsync(() => picking.LoadAsync(id, cancellationToken));

    private async Task<IActionResult> AttemptAsync(Func<Task<Pick>> step)
    {
        Pick pick;
        try
        {
            pick = await step();
        }
        catch (InvalidStockMoveException exception)
        {
            return new JsonResult(new { error = exception.Message }) { StatusCode = StatusCodes.Status422UnprocessableEntity };
        }

        return Json(new JsonObject
        {
            ["pick"] = new JsonObject { ["id"] = pick.Id, ["order"] = pick.OrderNumber, ["status"] = pick.Status.Value, ["short"] = pick.IsShort },
        });
    }
}
