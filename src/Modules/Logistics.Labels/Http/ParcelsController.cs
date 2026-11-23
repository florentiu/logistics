using System.Text.Json.Nodes;
using Logistics.Labels.Domain;
using Logistics.Platform.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Labels.Http;

/// <summary>
/// <code>
/// GET    /api/parcels                 coletele din planul de azi, grupate pe transport
/// GET    /api/parcels/{comanda}/{n}   câmpurile foii (valoarea de acum + cea automată)
/// PUT    /api/parcels/{comanda}/{n}   salvează corecturile ({fields: {cheie: valoare}})
/// DELETE /api/parcels/{comanda}/{n}   revine la datele automate
/// </code>
/// Ziua foii: <c>?date=yyyy-MM-dd</c>, implicit mâine.
/// </summary>
[ApiController]
public sealed class ParcelsController(ParcelList parcels, ParcelLabels labels, TimeProvider clock) : Controller
{
    [HttpGet("api/parcels")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken) =>
        Json(new JsonObject { ["groups"] = new JsonArray([.. (await parcels.GroupsAsync(cancellationToken)).Select(g => (JsonNode?)g.ToJson())]) });

    [HttpGet("api/parcels/{order}/{n:int}")]
    public async Task<IActionResult> ShowAsync(string order, int n, CancellationToken cancellationToken) =>
        await labels.FieldsAsync(order, n, Request.DeliveryDay(clock), cancellationToken) is { } fields
            ? Json(fields.ToJson())
            : Problem(detail: "Coletul nu există.", statusCode: StatusCodes.Status404NotFound);

    [HttpPut("api/parcels/{order}/{n:int}")]
    public async Task<IActionResult> UpdateAsync(string order, int n, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CorrectionRequest? request, CancellationToken cancellationToken)
    {
        var form = CorrectionForm.Submit(request?.Fields ?? new Dictionary<string, string>());
        if (!form.IsValid)
        {
            return this.FieldErrors("Verifică câmpurile marcate.", form.Errors);
        }
        await labels.SaveAsync(order, n, Request.DeliveryDay(clock), form.Values, cancellationToken);

        return await ShowAsync(order, n, cancellationToken);
    }

    [HttpDelete("api/parcels/{order}/{n:int}")]
    public async Task<IActionResult> ResetAsync(string order, int n, CancellationToken cancellationToken)
    {
        await labels.ResetAsync(order, n, Request.DeliveryDay(clock), cancellationToken);

        return await ShowAsync(order, n, cancellationToken);
    }
}

/// <summary>Câmpurile unei foi, cum le-a scris omul: cheia din <see cref="LabelField"/> → text.</summary>
public sealed record CorrectionRequest(IReadOnlyDictionary<string, string>? Fields);
