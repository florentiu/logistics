using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Attention;

/// <summary>
/// <c>GET /api/attention</c>: ce e de rezolvat acum, din toate funcțiile:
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
