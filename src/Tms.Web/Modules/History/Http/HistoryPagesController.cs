using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Tms.History;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.History.Http;

/// <summary>Pagina Istoric: cine a mutat, a confirmat și a corectat într-o zi (<c>?date=</c>, implicit azi; <c>?q=</c> comandă sau colet).</summary>
public sealed class HistoryPagesController(HistoryLog history, TimeProvider clock) : Controller
{
    [HttpGet("history")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var day = Request.DayOrToday(clock);
        var text = Texts.Trim(q ?? "");

        ViewData["Title"] = "Istoric";

        return View("~/Modules/History/Views/Index.cshtml", new HistoryPage(
            await history.OfDayAsync(day, text, cancellationToken).ConfigureAwait(false),
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            text));
    }
}

/// <summary>Pagina Istoric: acțiunile zilei, cele mai noi întâi, după căutare.</summary>
public sealed record HistoryPage(IReadOnlyList<Entry> Entries, string Date, string Query);
