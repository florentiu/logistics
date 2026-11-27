using Logistics.Domain.Inbound;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Inbound;

/// <summary>
/// Pagina Razor Neconformități, randată pe server (<c>Assets/pages/inbound.js</c> face lămurirea prin
/// <see cref="ArrivalStepsApiController"/>). Lista sosirilor, recepția și rampele sunt în aplicația React
/// (<see cref="ArrivalListApiController"/>, <see cref="ArrivalApiController"/>, <see cref="ArrivalDocksApiController"/>).
/// </summary>
public sealed class InboundPagesController(IArrivalRepository arrivals) : Controller
{
    /// <summary>Sosirile recepționate cu diferențe încă nelămurite, căutate după aviz, furnizor sau produs, pe pagini (<c>?page=</c>).</summary>
    [HttpGet("inbound/issues")]
    public async Task<IActionResult> IssuesAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var issues = await arrivals.WithOpenIssuesAsync(cancellationToken).ConfigureAwait(false);

        ViewData["Title"] = "Neconformități";

        return View("~/Views/Inbound/Issues.cshtml", IssuesPage.Of(issues, (q ?? "").Trim(), Request));
    }
}
