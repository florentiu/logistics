using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Tms.Web.Search;

namespace Tms.Web.Modules.Platform.Http;

/// <summary>
/// <c>GET /api/search?q=…</c>: căutarea aplicației (Ctrl K), în modulele pornite:
/// <c>{ groups: [{ title, hits: [{ title, detail, hint, url }] }] }</c>. Sub două caractere: nimic.
/// </summary>
[ApiController]
public sealed class SearchController(AppSearch search) : Controller
{
    [HttpGet("api/search")]
    public async Task<IActionResult> FindAsync(CancellationToken cancellationToken)
    {
        // ?q[]=… (o listă) vine sub cheia „q[]”, deci aici nu e text; ?q=a&q=b: ultimul, ca în PHP
        var query = Request.Query["q"] is { Count: > 0 } values ? values[^1] ?? "" : "";
        var groups = await search.FindAsync(query, cancellationToken);

        return Json(new JsonObject { ["groups"] = new JsonArray([.. groups.Select(g => (JsonNode?)g.ToJson())]) });
    }
}
