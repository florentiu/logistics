using Logistics.Domain.Inbound;
using Logistics.Web.Http;
using Logistics.Web.Search;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Inbound;

/// <summary>
/// Paginile Sosiri: lista zilei, rampele pe ore, recepția unei sosiri și neconformitățile,
/// randate pe server (<c>Assets/pages/inbound.js</c> face pașii prin <see cref="ArrivalsApiController"/>).
/// </summary>
public sealed class InboundPagesController(IArrivalRepository arrivals, IDocks docks, InboundService inbound, TimeProvider clock) : Controller
{
    /// <summary>
    /// Sosirile zilei (<c>?date=</c>, implicit azi; <c>?status=</c>; <c>?q=</c> aviz, furnizor sau număr
    /// auto), pe pagini (<c>?page=</c>), cu pasul următor al fiecăreia.
    /// </summary>
    [HttpGet("inbound")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? status, [FromQuery] string? q, CancellationToken cancellationToken)
    {
        var date = Request.DayOrToday(clock);
        var all = await arrivals.OfDayAsync(date, cancellationToken).ConfigureAwait(false);
        var chosen = ArrivalStatus.TryFrom(status ?? "");
        var query = (q ?? "").Trim();
        var text = AppSearch.Normalize(query);
        IReadOnlyList<Arrival> found =
        [
            .. all.Where(a => (chosen is null || a.Status == chosen)
                && (text.Length == 0 || AppSearch.Normalize($"{a.Number} {a.Supplier} {a.Plate}").Contains(text, StringComparison.Ordinal))),
        ];
        var pager = Pager.For(Request, found.Count);
        var counts = Enum.GetValues<ArrivalStatus>().ToDictionary(s => s, s => all.Count(a => a.Status == s));
        var numbers = await docks.NumbersAsync(cancellationToken).ConfigureAwait(false);

        ViewData["Title"] = "Sosiri";

        return View("~/Views/Inbound/Index.cshtml", new ArrivalsPage(pager.OnPage(found), all.Count, counts, numbers, inbound.Rules, clock.GetLocalNow(), date, chosen, query, pager));
    }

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
