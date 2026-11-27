using System.Globalization;
using Logistics.Domain.History;
using Logistics.Domain.Shared;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.History;

/// <summary>
/// <c>GET /api/history?date=&amp;q=&amp;action=&amp;page=</c>: acțiunile zilei (fără zi, azi), cele
/// mai noi întâi, câte <see cref="Pager.DefaultPerPage"/> pe pagină, după referință și tipul
/// acțiunii; o pagină de după ultima dă ultima pagină. Textul fiecărei acțiuni îl face serverul
/// (<see cref="Entry.Description"/>). Tot aici, tipurile de acțiune pentru filtru, după nume.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class HistoryApiController(IHistorySearch history, TimeProvider clock) : ControllerBase
{
    [HttpGet("api/history")]
    [ProducesResponseType<HistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<HistoryResponse> GetAsync(
        [FromQuery] DateOnly? date,
        [FromQuery] string? q,
        [FromQuery] string? action,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var day = date ?? DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var perPage = Pager.DefaultPerPage;
        var (entries, total) = await history.ReadPageAsync(
            day, (q ?? "").Trim(), HistoryAction.TryFrom(action ?? ""), page, perPage, cancellationToken).ConfigureAwait(false);
        var lastPage = Math.Max((total + perPage - 1) / perPage, 1);

        return new HistoryResponse(
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            [.. entries.Select(HistoryEntryResponse.From)],
            total,
            Math.Clamp(page, 1, lastPage),
            perPage,
            [.. Enum.GetValues<HistoryAction>()
                .Select(type => new HistoryActionOption(type.Value, type.Title))
                .OrderBy(option => option.Title, StringComparer.Create(RomanianFormat.Culture, ignoreCase: false))]);
    }
}

/// <summary>O pagină din istoricul zilei (<c>date</c>, yyyy-MM-dd), totalul filtrat și tipurile de acțiune.</summary>
public sealed record HistoryResponse(
    string Date,
    IReadOnlyList<HistoryEntryResponse> Entries,
    int Total,
    int Page,
    int PerPage,
    IReadOnlyList<HistoryActionOption> Actions);

/// <summary>O acțiune: când, ce (cheia și numele), cine, referința și ce s-a întâmplat, pe scurt.</summary>
public sealed record HistoryEntryResponse(DateTimeOffset At, string Action, string ActionTitle, string Actor, string Subject, string Description)
{
    public static HistoryEntryResponse From(Entry entry) =>
        new(entry.At, entry.Action.Value, entry.Action.Title, entry.Actor.Name, entry.Subject, entry.Description());
}

/// <summary>Un tip de acțiune din filtru: cheia (<c>?action=</c>) și numele.</summary>
public sealed record HistoryActionOption(string Value, string Title);
