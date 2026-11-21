using System.Text.Json.Nodes;
using Logistics.Web.Attention;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Modules.Platform.Http;

/// <summary>
/// <c>GET /api/attention</c>: ce e de rezolvat acum, din modulele pornite:
/// <c>{ items: [{ key, severity, severityTitle, title, detail, url }], counts: { critical, warning, info } }</c>.
/// </summary>
[ApiController]
public sealed class AttentionController(AttentionCenter attention) : Controller
{
    [HttpGet("api/attention")]
    public async Task<IActionResult> ItemsAsync(CancellationToken cancellationToken)
    {
        var items = await attention.ItemsAsync(cancellationToken);

        return Json(new JsonObject
        {
            ["items"] = new JsonArray([.. items.Select(i => (JsonNode?)i.ToJson())]),
            ["counts"] = AttentionCenter.Counts(items),
        });
    }
}
