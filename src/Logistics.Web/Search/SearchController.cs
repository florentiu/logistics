using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Search;

/// <summary>
/// <c>GET /api/search?q=…</c>: căutarea aplicației (Ctrl K), în toate sursele: grupurile (câte unul pe
/// sursă, cu rezultatele ei: titlul, detaliul, indiciul și adresa). Sub două caractere: niciun grup.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class SearchController(AppSearch search) : ControllerBase
{
    [HttpGet("api/search")]
    [ProducesResponseType<SearchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<SearchResponse> FindAsync([FromQuery] string? q, CancellationToken cancellationToken) =>
        new(await search.FindAsync(q ?? "", cancellationToken).ConfigureAwait(false));
}

/// <summary>Ce a găsit căutarea, pe surse.</summary>
public sealed record SearchResponse(IReadOnlyList<SearchGroup> Groups);
