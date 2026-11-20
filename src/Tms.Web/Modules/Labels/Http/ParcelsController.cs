using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Labels;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Labels.Http;

/// <summary>
/// <code>
/// GET    /api/parcels                 coletele din planul de azi, grupate pe transport
/// GET    /api/parcels/{comanda}/{n}   câmpurile foii (valoarea de acum + cea automată)
/// PUT    /api/parcels/{comanda}/{n}   salvează corecturile ({fields: {cheie: valoare}})
/// DELETE /api/parcels/{comanda}/{n}   revine la datele automate
/// </code>
/// Ziua foii: <c>?date=yyyy-MM-dd</c>, implicit mâine.
/// </summary>
public sealed class ParcelsController(ParcelList parcels, ParcelLabels labels, TimeProvider clock) : Controller
{
    [HttpGet("api/parcels")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken) =>
        Json(new JsonObject { ["groups"] = new JsonArray([.. (await parcels.GroupsAsync(cancellationToken)).Select(g => (JsonNode?)g.ToJson())]) });

    [HttpGet("api/parcels/{order}/{n:int}")]
    public async Task<IActionResult> ShowAsync(string order, int n, CancellationToken cancellationToken) =>
        await labels.FieldsAsync(order, n, Request.Day(clock), cancellationToken) is { } fields
            ? Json(fields.ToJson())
            : new JsonResult(new { error = "Coletul nu există." }) { StatusCode = StatusCodes.Status404NotFound };

    [HttpPut("api/parcels/{order}/{n:int}")]
    public async Task<IActionResult> UpdateAsync(string order, int n, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body, CancellationToken cancellationToken)
    {
        var form = CorrectionForm.Submit((body as JsonObject)?["fields"] as JsonObject ?? []);
        if (!form.IsValid)
        {
            return new JsonResult(new JsonObject
            {
                ["error"] = "Verifică câmpurile marcate.",
                ["errors"] = new JsonObject(form.Errors.Select(e => KeyValuePair.Create(e.Key, (JsonNode?)e.Value))),
            })
            { StatusCode = StatusCodes.Status422UnprocessableEntity };
        }
        await labels.SaveAsync(order, n, Request.Day(clock), form.Values, cancellationToken);

        return await ShowAsync(order, n, cancellationToken);
    }

    [HttpDelete("api/parcels/{order}/{n:int}")]
    public async Task<IActionResult> ResetAsync(string order, int n, CancellationToken cancellationToken)
    {
        await labels.ResetAsync(order, n, Request.Day(clock), cancellationToken);

        return await ShowAsync(order, n, cancellationToken);
    }
}
