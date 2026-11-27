using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Attention;

/// <summary>
/// <c>GET /api/attention</c>: ce e de rezolvat acum, din toate funcțiile (cele critice întâi), și câte
/// sunt din fiecare gravitate.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class AttentionController(AttentionCenter attention) : ControllerBase
{
    [HttpGet("api/attention")]
    [ProducesResponseType<AttentionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<AttentionResponse> ItemsAsync(CancellationToken cancellationToken)
    {
        var items = await attention.ItemsAsync(cancellationToken).ConfigureAwait(false);

        return new AttentionResponse([.. items.Select(AttentionEntry.From)], AttentionCounts.Of(items));
    }
}

/// <summary>Ce e de rezolvat și câte sunt din fiecare gravitate.</summary>
public sealed record AttentionResponse(IReadOnlyList<AttentionEntry> Items, AttentionCounts Counts);

/// <summary>Un lucru de rezolvat: cheia, gravitatea (<c>critical</c>, <c>warning</c>, <c>info</c>) și numele ei, ce e, ce urmează și pagina unde se rezolvă.</summary>
public sealed record AttentionEntry(string Key, string Severity, string SeverityTitle, string Title, string Detail, string Url)
{
    public static AttentionEntry From(AttentionItem item) =>
        new(item.Key, item.Severity.Value, item.Severity.Title, item.Title, item.Detail, item.Url);
}

/// <summary>Câte sunt din fiecare gravitate.</summary>
public sealed record AttentionCounts(int Critical, int Warning, int Info)
{
    public static AttentionCounts Of(IReadOnlyList<AttentionItem> items) =>
        new(Count(items, Severity.Critical), Count(items, Severity.Warning), Count(items, Severity.Info));

    private static int Count(IReadOnlyList<AttentionItem> items, Severity severity) => items.Count(item => item.Severity == severity);
}
