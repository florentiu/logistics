using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Inbound;
using Tms.Shared;

namespace Tms.Web.Modules.Inbound.Http;

/// <summary>
/// Pașii unei sosiri, din paginile Sosiri și Recepție:
/// <code>
/// POST /api/arrivals/{id}/check-in  { plate }       camionul la poartă
/// POST /api/arrivals/{id}/dock      { dock }        la rampă, începe descărcarea
/// POST /api/arrivals/{id}/receive   { lines: { cod: { received, damaged } } }
/// POST /api/arrivals/{id}/depart                    camionul a plecat
/// POST /api/arrivals/{id}/cancel                    avizul nu mai vine
/// POST /api/arrivals/{id}/resolve   { note }        diferențele sunt lămurite
/// </code>
/// </summary>
[Route("api/arrivals/{id:int}")]
public sealed class ArrivalsApiController(InboundService inbound) : Controller
{
    [HttpPost("check-in")]
    public Task<IActionResult> CheckInAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body, CancellationToken cancellationToken) =>
        AttemptAsync(() => inbound.CheckInAsync(id, body?["plate"].ReadString() ?? "", cancellationToken));

    [HttpPost("dock")]
    public Task<IActionResult> DockAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body, CancellationToken cancellationToken) =>
        AttemptAsync(() => inbound.DockAsync(id, body?["dock"].ReadInt32() ?? 0, cancellationToken));

    [HttpPost("receive")]
    public async Task<IActionResult> ReceiveAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body, CancellationToken cancellationToken)
    {
        var counts = new OrderedDictionary<string, LineCount>();
        IEnumerable<KeyValuePair<string, JsonNode?>> lines = (body as JsonObject)?["lines"] switch
        {
            JsonObject byCode => byCode,
            JsonArray list => list.Select((line, i) => KeyValuePair.Create(i.ToString(System.Globalization.CultureInfo.InvariantCulture), line)), // ca un array PHP cu chei 0, 1, ...
            _ => [],
        };
        foreach (var (code, count) in lines)
        {
            var received = (count as JsonObject)?["received"];
            var damaged = count is JsonObject line ? line["damaged"] ?? JsonValue.Create(0) : null;
            if (!received.IsNumeric || !damaged.IsNumeric)
            {
                return new JsonResult(new { error = "Scrie cantitățile ca numere." }) { StatusCode = StatusCodes.Status422UnprocessableEntity };
            }
            counts[code] = new LineCount(received.ReadDouble(), damaged.ReadDouble());
        }

        return await AttemptAsync(() => inbound.ReceiveAsync(id, counts, cancellationToken));
    }

    [HttpPost("depart")]
    public Task<IActionResult> DepartAsync(int id, CancellationToken cancellationToken) =>
        AttemptAsync(() => inbound.DepartAsync(id, cancellationToken));

    [HttpPost("cancel")]
    public Task<IActionResult> CancelAsync(int id, CancellationToken cancellationToken) =>
        AttemptAsync(() => inbound.CancelAsync(id, cancellationToken));

    [HttpPost("resolve")]
    public Task<IActionResult> ResolveAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body, CancellationToken cancellationToken) =>
        AttemptAsync(() => inbound.ResolveAsync(id, body?["note"].ReadString() ?? "", cancellationToken));

    private async Task<IActionResult> AttemptAsync(Func<Task<Arrival>> step)
    {
        Arrival arrival;
        try
        {
            arrival = await step();
        }
        catch (ArrivalNotFoundException exception)
        {
            return new JsonResult(new { error = exception.Message }) { StatusCode = StatusCodes.Status404NotFound };
        }
        catch (InvalidArrivalStepException exception)
        {
            return new JsonResult(new { error = exception.Message }) { StatusCode = StatusCodes.Status422UnprocessableEntity };
        }

        return Json(new JsonObject
        {
            ["arrival"] = new JsonObject
            {
                ["id"] = arrival.Id,
                ["number"] = arrival.Number,
                ["status"] = arrival.Status.Value,
                ["title"] = arrival.Status.Title,
                ["dock"] = arrival.Dock,
                ["plate"] = arrival.Plate,
                ["issues"] = arrival.Issues.Count,
            },
        });
    }
}
