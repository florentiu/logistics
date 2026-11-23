using Logistics.Kernel;
using Logistics.Planning.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Planning.Http;

/// <summary>
/// <code>
/// GET    /api/plan           planul de azi (propunere + mutări)
/// POST   /api/plan/moves     {orders: ["CMD-30001"], target: "platforma" | "vehicle:v1" | null}
/// DELETE /api/plan/moves     anulează toate mutările
/// POST   /api/plan/confirm   confirmă planul de azi
/// </code>
/// </summary>
[ApiController]
public sealed class PlanController(PlanService planning) : Controller
{
    [HttpGet("api/plan")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken) =>
        Json(DayPlanResponse.From(await planning.PlanAsync(cancellationToken)));

    [HttpPost("api/plan/moves")]
    public async Task<IActionResult> MoveAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] MoveRequest? request, CancellationToken cancellationToken)
    {
        var orders = request?.Orders ?? [];
        if (orders.Count == 0 || !await planning.IsTargetAsync(request?.Target, cancellationToken))
        {
            return Problem(detail: "Comandă sau destinație necunoscută.", statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        // IsTargetAsync a verificat deja: fără destinație înseamnă „înapoi la propunerea automată”
        await planning.MoveAsync(orders, string.IsNullOrEmpty(request?.Target) ? null : MoveTarget.Parse(request.Target), cancellationToken);

        return Json(DayPlanResponse.From(await planning.PlanAsync(cancellationToken)));
    }

    [HttpDelete("api/plan/moves")]
    public async Task<IActionResult> ClearMovesAsync(CancellationToken cancellationToken)
    {
        await planning.ClearMovesAsync(cancellationToken);

        return Json(DayPlanResponse.From(await planning.PlanAsync(cancellationToken)));
    }

    [HttpPost("api/plan/confirm")]
    public async Task<IActionResult> ConfirmAsync(CancellationToken cancellationToken)
    {
        try
        {
            return Json(DayPlanResponse.From(await planning.ConfirmAsync(cancellationToken)));
        }
        catch (DomainException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
        }
    }
}

/// <summary>Comenzile mutate și unde („curier”, „vehicle:v1”; fără = înapoi la propunerea automată).</summary>
public sealed record MoveRequest(IReadOnlyList<string>? Orders, string? Target);
