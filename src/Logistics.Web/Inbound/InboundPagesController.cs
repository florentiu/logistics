using Logistics.Domain.Inbound;
using Logistics.Web.Http;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Inbound;

/// <summary>
/// Paginile Razor din Sosiri: rampele pe ore, recepția unei sosiri și neconformitățile, randate pe server
/// (<c>Assets/pages/inbound.js</c> face pașii prin <see cref="ArrivalsApiController"/>). Lista sosirilor e în
/// aplicația React (<see cref="ArrivalListApiController"/>).
/// </summary>
public sealed class InboundPagesController(IArrivalRepository arrivals, IDocks docks, InboundService inbound, TimeProvider clock) : Controller
{
    /// <summary>Rampele zilei, pe ore: programările și ce se descarcă acum.</summary>
    [HttpGet("inbound/docks")]
    public async Task<IActionResult> DocksAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetLocalNow();
        var date = Request.AskedDay ?? DateOnly.FromDateTime(now.DateTime);
        IReadOnlyList<Arrival> day = [.. (await arrivals.OfDayAsync(date, cancellationToken).ConfigureAwait(false)).Where(a => a.Status != ArrivalStatus.Cancelled)];
        var numbers = await docks.NumbersAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<int, Arrival> active = [];
        if (date == DateOnly.FromDateTime(now.DateTime))
        {
            foreach (var arrival in await arrivals.UnloadingAsync(cancellationToken).ConfigureAwait(false))
            {
                if (numbers.Contains(arrival.Dock!.Value))
                {
                    active.TryAdd(arrival.Dock.Value, arrival);
                }
            }
        }

        ViewData["Title"] = "Rampe";

        return View("~/Views/Inbound/Docks.cshtml", DocksPage.For(day, numbers, inbound.Rules, date, now, active));
    }

    /// <summary>Recepția unei sosiri: cât a venit din fiecare produs și cât e deteriorat.</summary>
    [HttpGet("inbound/receive/{id:int}")]
    public async Task<IActionResult> ReceiveAsync(int id, CancellationToken cancellationToken)
    {
        if (await arrivals.FindAsync(id, cancellationToken).ConfigureAwait(false) is not { } arrival)
        {
            return NotFound();
        }

        ViewData["Title"] = $"Recepție {arrival.Number}";

        return View("~/Views/Inbound/Receive.cshtml", arrival);
    }

    /// <summary>Sosirile recepționate cu diferențe încă nelămurite, căutate după aviz, furnizor sau produs, pe pagini (<c>?page=</c>).</summary>
    [HttpGet("inbound/issues")]
    public async Task<IActionResult> IssuesAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var issues = await arrivals.WithOpenIssuesAsync(cancellationToken).ConfigureAwait(false);

        ViewData["Title"] = "Neconformități";

        return View("~/Views/Inbound/Issues.cshtml", IssuesPage.Of(issues, (q ?? "").Trim(), Request));
    }
}
