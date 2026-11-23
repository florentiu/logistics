using System.Globalization;
using Logistics.History.Domain;
using Logistics.History.Infrastructure;
using Logistics.Platform.Http;
using Logistics.Platform.Modules;
using Logistics.Platform.Pages;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace Logistics.History.Http;

/// <summary>Registrul acțiunilor din ziua aleasă, cu filtre după referință și tip de acțiune.</summary>
public sealed class HistoryPagesController(DbHistoryRepository history, TimeProvider clock) : Controller
{
    private const int PerPage = 50;

    [HttpGet("history")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? q, [FromQuery] string? action, CancellationToken cancellationToken)
    {
        var day = Request.DayOrToday(clock);
        var date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var text = (q ?? "").Trim();
        var chosen = HistoryAction.TryFrom(action ?? "");
        var requestedPage = Pager.CurrentPage(Request);
        var (entries, total) = await history.ReadPageAsync(day, text, chosen, requestedPage, PerPage, cancellationToken).ConfigureAwait(false);
        List<KeyValuePair<string, StringValues>> filters = [new("date", date)];
        if (text.Length > 0)
        {
            filters.Add(new("q", text));
        }
        if (chosen is { } type)
        {
            filters.Add(new("action", type.Value));
        }
        var pager = new Pager(requestedPage, PerPage, total, Url.Content("~/history"), filters);

        ViewData["Title"] = "Istoric";

        return View("~/Views/History/Index.cshtml", new HistoryPage(entries, date, text, chosen, pager));
    }
}

public sealed record HistoryPage(IReadOnlyList<Entry> Entries, string Date, string Query, HistoryAction? Action, Pager Pager)
{
    public bool HasFilters => Query.Length > 0 || Action.HasValue;
}
