using Logistics.Inbound;
using Logistics.Web.Infrastructure;
using Logistics.Web.Search;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Modules.Inbound.Http;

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
        var query = (q ?? "").Trim();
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
        var now = clock.GetLocalNow();
        var date = Request.AskedDay ?? DateOnly.FromDateTime(now.DateTime);
        IReadOnlyList<Arrival> day = [.. (await arrivals.OfDayAsync(date, cancellationToken).ConfigureAwait(false)).Where(a => a.Status != ArrivalStatus.Cancelled)];
        Dictionary<int, Arrival> active = [];
        if (date == DateOnly.FromDateTime(now.DateTime))
        {
            var docks = await Task.WhenAll(inbound.Rules.DockNumbers.Select(async dock =>
                (Dock: dock, Arrival: await arrivals.UnloadingAtAsync(dock, cancellationToken).ConfigureAwait(false)))).ConfigureAwait(false);
            foreach (var (dock, arrival) in docks)
            {
                if (arrival is not null)
                {
                    active.Add(dock, arrival);
                }
            }
        }

        ViewData["Title"] = "Rampe";

        return View("~/Modules/Inbound/Views/Docks.cshtml", DocksPage.For(day, inbound.Rules, date, now, active));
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

    /// <summary>Sosirile recepționate cu diferențe încă nelămurite, căutate după aviz, furnizor sau produs.</summary>
    [HttpGet("inbound/issues")]
    public async Task<IActionResult> IssuesAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var issues = await arrivals.WithOpenIssuesAsync(cancellationToken).ConfigureAwait(false);

        ViewData["Title"] = "Neconformități";

        return View("~/Modules/Inbound/Views/Issues.cshtml", IssuesPage.Of(issues, (q ?? "").Trim()));
    }
}
