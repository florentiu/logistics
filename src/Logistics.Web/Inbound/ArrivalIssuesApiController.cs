using Logistics.Domain.Inbound;
using Logistics.Web.Search;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Inbound;

/// <summary>
/// <c>GET /api/arrivals/issues?q=&amp;page=</c>: pagina Neconformități, avizele recepționate cu diferențe încă
/// nelămurite, în ordinea recepției, câte 50 pe pagină, după căutare (aviz, furnizor sau un produs cu
/// diferențe, fără diacritice); un aviz găsit își păstrează toate diferențele, iar o pagină de după ultima
/// dă ultima pagină.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class ArrivalIssuesApiController(IArrivalRepository arrivals) : ControllerBase
{
    [HttpGet("api/arrivals/issues")]
    [ProducesResponseType<IssuesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IssuesResponse> GetAsync([FromQuery] string? q, [FromQuery] int page = 1, CancellationToken cancellationToken = default)
    {
        var open = await arrivals.WithOpenIssuesAsync(cancellationToken).ConfigureAwait(false);
        var needle = AppSearch.Normalize(q ?? "");
        List<Arrival> found =
        [
            .. open.Where(arrival => needle.Length == 0
                || AppSearch.Normalize($"{arrival.Number} {arrival.Supplier}").Contains(needle, StringComparison.Ordinal)
                || arrival.Lines.Any(line => line.HasIssue
                    && AppSearch.Normalize($"{line.Code} {line.Name}").Contains(needle, StringComparison.Ordinal))),
        ];
        var per = Pager.DefaultPerPage;
        var current = Math.Clamp(page, 1, Math.Max((found.Count + per - 1) / per, 1));

        return new IssuesResponse(
            [.. found.Skip((current - 1) * per).Take(per).Select(IssueEntry.From)],
            found.Count,
            current,
            per,
            open.Count);
    }
}

/// <summary>O pagină din avizele cu diferențe nelămurite: <c>Found</c> găsite din <c>Total</c>.</summary>
public sealed record IssuesResponse(IReadOnlyList<IssueEntry> Issues, int Found, int Page, int PerPage, int Total);

/// <summary>Un aviz cu diferențe: numărul, furnizorul, când s-a recepționat și produsele cu diferențe.</summary>
public sealed record IssueEntry(int Id, string Number, string Supplier, DateTimeOffset? ReceivedAt, IReadOnlyList<IssueLineEntry> Lines)
{
    public static IssueEntry From(Arrival arrival) => new(
        arrival.Id!.Value,
        arrival.Number,
        arrival.Supplier,
        arrival.ReceivedAt,
        [.. arrival.Issues.Select(line => new IssueLineEntry(line.Code, line.Name, line.Issue(), line.Expected, line.Unit))]);
}

/// <summary>Un produs cu diferențe: codul, numele, diferența („în plus 1 BUC”) și cât s-a anunțat.</summary>
public sealed record IssueLineEntry(string Code, string Name, string Issue, decimal Expected, string Unit);
