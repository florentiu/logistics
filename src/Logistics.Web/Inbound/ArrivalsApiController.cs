using System.Text.Json.Nodes;
using Logistics.Domain.Inbound;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Inbound;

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
[ApiController]
public sealed class ArrivalsApiController(InboundService inbound) : Controller
{
    [HttpPost("check-in")]
    public Task<IActionResult> CheckInAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CheckInRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => inbound.CheckInAsync(id, request?.Plate ?? "", cancellationToken));

    [HttpPost("dock")]
    public Task<IActionResult> DockAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DockRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => inbound.DockAsync(id, request?.Dock ?? 0, cancellationToken));

    [HttpPost("receive")]
    public async Task<IActionResult> ReceiveAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReceiveRequest? request, CancellationToken cancellationToken)
    {
        var counts = new OrderedDictionary<string, LineCount>();
        foreach (var (code, count) in request?.Lines ?? new Dictionary<string, LineCountRequest>())
        {
            if (count.Received is not { } received)
            {
                return Problem(detail: "Scrie cantitățile ca numere.", statusCode: StatusCodes.Status422UnprocessableEntity);
            }
            // loturile marfii bune (fără: marfa n-are lot); un singur lot fără cantitate e toată marfa bună
            List<LineBatch> batches = [];
            foreach (var batch in count.Batches ?? [])
            {
                DateOnly? expires = null;
                if (!string.IsNullOrWhiteSpace(batch.Expires))
                {
                    if (!DateOnly.TryParseExact(batch.Expires, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date))
                    {
                        return Problem(detail: "Scrie data expirării ca dată (zz.ll.aaaa).", statusCode: StatusCodes.Status422UnprocessableEntity);
                    }
                    expires = date;
                }
                batches.Add(new LineBatch(batch.Number ?? "", expires, batch.Quantity ?? 0));
            }
            counts[code] = new LineCount(received, count.Damaged ?? 0, batches.Count > 0 ? batches : null);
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
    public Task<IActionResult> ResolveAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ResolveRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => inbound.ResolveAsync(id, request?.Note ?? "", cancellationToken));

    private async Task<IActionResult> AttemptAsync(Func<Task<Arrival>> step)
    {
        Arrival arrival;
        try
        {
            arrival = await step();
        }
        catch (ArrivalNotFoundException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (InvalidArrivalStepException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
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

/// <summary>Camionul la poartă: numărul lui.</summary>
public sealed record CheckInRequest(string? Plate);

/// <summary>Rampa la care trage camionul.</summary>
public sealed record DockRequest(int? Dock);

/// <summary>Ce s-a primit: cod produs → cât a venit, cât e deteriorat și loturile marfii bune.</summary>
public sealed record ReceiveRequest(IReadOnlyDictionary<string, LineCountRequest>? Lines);

public sealed record LineCountRequest(decimal? Received, decimal? Damaged, IReadOnlyList<BatchRequest>? Batches = null);

/// <summary>Un lot: numărul (gol: fără), data expirării (aaaa-ll-zz; goală: nu expiră) și cât (lipsă la un singur lot: toată marfa bună).</summary>
public sealed record BatchRequest(string? Number, string? Expires, decimal? Quantity);

/// <summary>Cum s-au lămurit diferențele.</summary>
public sealed record ResolveRequest(string? Note);
