using System.Globalization;
using Logistics.Domain.Planning;
using Logistics.Domain.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Planning;

/// <summary>
/// <code>
/// GET    /api/plan           planul de azi (propunere + mutări)
/// GET    /api/plan?date=…    planul confirmat al altei zile, doar de citit (404 dacă nu e confirmat)
/// POST   /api/plan/moves     {orders: ["CMD-30001"], target: "platforma" | "vehicle:v1" | null}
/// DELETE /api/plan/moves     anulează toate mutările
/// POST   /api/plan/confirm   confirmă planul de azi
/// </code>
/// </summary>
[ApiController]
public sealed class PlanController(PlanService planning, TimeProvider clock) : ControllerBase
{
    [HttpGet("api/plan")]
    [ProducesResponseType<PlanResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> IndexAsync([FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        if (date is not { } day || day == DateOnly.FromDateTime(clock.GetLocalNow().DateTime))
        {
            return Ok(PlanResponse.From(await planning.PlanAsync(cancellationToken)));
        }

        return await planning.ConfirmedAsync(day, cancellationToken) is { } confirmed
            ? Ok(PlanResponse.From(confirmed))
            : Problem(detail: $"Planul din {day.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)} nu e confirmat.", statusCode: StatusCodes.Status404NotFound);
    }

    [HttpPost("api/plan/moves")]
    [ProducesResponseType<PlanResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MoveAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] MoveRequest? request, CancellationToken cancellationToken)
    {
        var orders = request?.Orders ?? [];
        if (orders.Count == 0 || !await planning.IsTargetAsync(request?.Target, cancellationToken))
        {
            return Problem(detail: "Comandă sau destinație necunoscută.", statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        // IsTargetAsync a verificat deja: fără destinație înseamnă „înapoi la propunerea automată”
        await planning.MoveAsync(orders, string.IsNullOrEmpty(request?.Target) ? null : MoveTarget.Parse(request.Target), cancellationToken);

        return Ok(PlanResponse.From(await planning.PlanAsync(cancellationToken)));
    }

    [HttpDelete("api/plan/moves")]
    public async Task<PlanResponse> ClearMovesAsync(CancellationToken cancellationToken)
    {
        await planning.ClearMovesAsync(cancellationToken);

        return PlanResponse.From(await planning.PlanAsync(cancellationToken));
    }

    [HttpPost("api/plan/confirm")]
    [ProducesResponseType<PlanResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmAsync(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(PlanResponse.From(await planning.ConfirmAsync(cancellationToken)));
        }
        catch (DomainException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
        }
    }
}

/// <summary>Comenzile mutate și unde („curier”, „vehicle:v1”; fără = înapoi la propunerea automată).</summary>
public sealed record MoveRequest(IReadOnlyList<string>? Orders, string? Target);
