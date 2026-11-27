using Logistics.Domain.Planning;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Planning;

/// <summary>
/// <c>GET /api/status</c>: ce arată bara de status a aplicației React, din planul de azi: ora limită și
/// sfârșitul planificării (HH:mm), când s-a confirmat planul, câte comenzi sunt neplanificate și dacă
/// distanțele sunt estimate, pentru că rutarea nu răspunde. Doar atât, nu tot planul (<c>/api/plan</c>).
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class StatusApiController(PlanService planning) : ControllerBase
{
    [HttpGet("api/status")]
    [ProducesResponseType<StatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<StatusResponse> GetAsync(CancellationToken cancellationToken)
    {
        var day = await planning.PlanAsync(cancellationToken).ConfigureAwait(false);

        return new StatusResponse(
            day.Settings.Cutoff,
            day.Settings.PlanningEnd,
            day.ConfirmedAt is { } confirmed ? RomanianClock.Of(confirmed) : null,
            day.Plan.TotalsFor(Method.Neplanificat.Value).Count,
            !day.Plan.RealDistances);
    }
}

/// <summary>Starea zilei: ora limită și sfârșitul planificării (HH:mm), confirmarea, neplanificatele, distanțele estimate.</summary>
public sealed record StatusResponse(string Cutoff, string PlanningEnd, DateTimeOffset? ConfirmedAt, int Unplanned, bool DistancesEstimated);
