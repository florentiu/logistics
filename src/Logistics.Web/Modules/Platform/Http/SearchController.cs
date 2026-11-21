using System.Text.Json.Nodes;
using Logistics.Web.Search;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Modules.Platform.Http;

/// <summary>
/// <c>GET /api/search?q=…</c>: căutarea aplicației (Ctrl K), în modulele pornite:
/// <c>{ groups: [{ title, hits: [{ title, detail, hint, url }] }] }</c>. Sub două caractere: nimic.
/// </summary>
[ApiController]
public sealed class SearchController(AppSearch search) : Controller
{
    [HttpGet("api/search")]
    public async Task<IActionResult> FindAsync([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var groups = await search.FindAsync(q ?? "", cancellationToken);

        return Json(new JsonObject { ["groups"] = new JsonArray([.. groups.Select(g => (JsonNode?)g.ToJson())]) });
    }
}
