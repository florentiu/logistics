using System.Text.Json.Nodes;
using Logistics.Domain.Warehouse;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Warehouse;

/// <summary>
/// <code>
/// POST /api/picks/prepare                                        listele pentru toate comenzile fără listă
/// POST /api/picks/refill                                         completează din stoc toate listele cu lipsuri
/// POST /api/picks/{id}/refill                                    completează din stoc lipsurile unei liste
/// POST /api/picks/{id}/pick   { picked: { poziție: cantitate },   s-a cules (de pe raft în zona de expediere)
///                               version }
/// POST /api/picks/{id}/load                                      s-a încărcat (marfa iese din depozit)
/// POST /api/picks/{id}/route  { order: [poziții], version,        rândurile în ordinea traseului ales
///                               meters }                         (simularea din Locații 3D)
/// </code>
/// La culegere, <c>version</c> e versiunea listei pe care a văzut-o pagina (pozițiile sunt ale
/// ei): dacă lista s-a schimbat între timp, răspunsul e 409 (<see cref="Http.ConcurrentChangeFilter"/>).
/// </summary>
[ApiController]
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
    public async Task<IActionResult> PickAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PickRequest? request, CancellationToken cancellationToken)
    {
        var picked = new Dictionary<int, decimal>();
        foreach (var (position, quantity) in request?.Picked ?? new Dictionary<int, decimal?>())
        {
            if (quantity is not { } value)
            {
                return Problem(detail: "Scrie cantitățile ca numere.", statusCode: StatusCodes.Status422UnprocessableEntity);
            }
            picked[position] = value;
        }

        return await AttemptAsync(() => picking.PickAsync(id, picked, request?.Version, cancellationToken));
    }

    [HttpPost("api/picks/{id:int}/route")]
    public Task<IActionResult> RouteAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RouteRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => picking.ReorderAsync(id, request?.Order ?? [], request?.Version, request?.Meters, cancellationToken));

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
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        return Json(new JsonObject
        {
            ["pick"] = new JsonObject { ["id"] = pick.Id, ["order"] = pick.OrderNumber, ["status"] = pick.Status.Value, ["short"] = pick.IsShort },
        });
    }
}

/// <summary>Ce s-a cules: poziția rândului din lista văzută → cantitatea; și versiunea listei văzute.</summary>
public sealed record PickRequest(IReadOnlyDictionary<int, decimal?>? Picked, int? Version);

/// <summary>Ordinea traseului: pozițiile rândurilor din lista văzută, versiunea ei și lungimea traseului (m).</summary>
public sealed record RouteRequest(IReadOnlyList<int>? Order, int? Version, int? Meters);
