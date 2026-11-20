using Microsoft.AspNetCore.Mvc;
using Tms.Inbound;
using Tms.Shared;
using Tms.Web.Infrastructure;
using Tms.Web.Search;

namespace Tms.Web.Modules.Inbound.Http;

/// <summary>
/// Paginile Sosiri: lista zilei, rampele pe ore, recepția unei sosiri și neconformitățile,
/// randate pe server (<c>Assets/pages/inbound.js</c> face pașii prin <see cref="ArrivalsApiController"/>).
/// </summary>
public sealed class InboundPagesController(IArrivalRepository arrivals, InboundService inbound, TimeProvider clock) : Controller
{
    /// <summary>Sosirile zilei (<c>?date=</c>, implicit azi; <c>?status=</c>; <c>?q=</c> aviz, furnizor sau număr auto), cu pasul următor al fiecăreia.</summary>
    [HttpGet("inbound")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? status, [FromQuery] string? q, CancellationToken cancellationToken)
    {
        var date = Request.DayOrToday(clock);
        var all = await arrivals.OfDayAsync(date, cancellationToken).ConfigureAwait(false);
        var chosen = ArrivalStatus.TryFrom(status ?? "");
        var query = Texts.Trim(q ?? "");
        var text = AppSearch.Normalize(query);
        IReadOnlyList<Arrival> shown =
        [
            .. all.Where(a => (chosen is null || a.Status == chosen)
                && (text.Length == 0 || AppSearch.Normalize($"{a.Number} {a.Supplier} {a.Plate}").Contains(text, StringComparison.Ordinal))),
        ];
        var counts = Enum.GetValues<ArrivalStatus>().ToDictionary(s => s, s => all.Count(a => a.Status == s));

        ViewData["Title"] = "Sosiri";

        return View("~/Modules/Inbound/Views/Index.cshtml", new ArrivalsPage(shown, all.Count, counts, inbound.Rules, clock.GetLocalNow(), date, chosen, query));
    }

    /// <summary>Rampele zilei, pe ore: programările și ce se descarcă acum.</summary>
    [HttpGet("inbound/docks")]
    public async Task<IActionResult> DocksAsync(CancellationToken cancellationToken)
    {
        var date = Request.DayOrToday(clock);
        IReadOnlyList<Arrival> day = [.. (await arrivals.OfDayAsync(date, cancellationToken).ConfigureAwait(false)).Where(a => a.Status != ArrivalStatus.Cancelled)];

        ViewData["Title"] = "Rampe";

        return View("~/Modules/Inbound/Views/Docks.cshtml", DocksPage.For(day, inbound.Rules, date, clock.GetLocalNow()));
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

        return View("~/Modules/Inbound/Views/Receive.cshtml", arrival);
    }

    /// <summary>Sosirile recepționate cu diferențe încă nelămurite.</summary>
    [HttpGet("inbound/issues")]
    public async Task<IActionResult> IssuesAsync(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Neconformități";

        return View("~/Modules/Inbound/Views/Issues.cshtml", await arrivals.WithOpenIssuesAsync(cancellationToken).ConfigureAwait(false));
    }
}
