using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Logistics.Kernel;
using Logistics.Platform.Modules;
using Logistics.Shipping.Domain;
using Logistics.Shipping.Domain.Gateway;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Shipping.Http;

/// <summary>
/// <code>
/// PUT  /api/shipments/{id}/awb        {awb}            AWB scris de mână (De expediat → AWB generat)
/// POST /api/shipments/{id}/generate                    AWB generat de integrarea transportatorului
/// POST /api/shipments/{id}/status     {status, note}   altă stare, dacă drumul e permis
/// POST /api/shipments/{id}/resolve    {done, awb}      lămurește o cerere la transportator rămasă fără rezultat
/// GET  /api/shipments/{id}/events                      pașii expedierii
/// POST /api/shipments/track                            întreabă transportatorii unde au ajuns coletele
/// GET  /api/shipments/webhooks                         adresele de webhook ale firmei (doar admin)
/// GET  /shipments/{id}/label                           eticheta PDF, de la transportator
/// </code>
/// Un refuz e 422 cu <c>{ error }</c>. Când transportatorul n-a dat un răspuns clar, e tot 422,
/// cu <c>{ error, unanswered: true }</c>: cererea a rămas pe expediere, de lămurit.
/// </summary>
[ApiController]
public sealed class ShipmentsApiController(ShippingService shipping, ISecrets secrets, IUrlGenerator urls) : Controller
{
    /// <summary>Numele secretului cu tokenul webhook-ului Innoship.</summary>
    public const string WebhookSecret = "webhook.innoship";

    [HttpPut("api/shipments/{id:int}/awb")]
    public Task<IActionResult> AwbAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AwbRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => shipping.BookAsync(id, request?.Awb ?? "", cancellationToken));

    [HttpPost("api/shipments/{id:int}/generate")]
    public Task<IActionResult> GenerateAsync(int id, CancellationToken cancellationToken) =>
        AttemptAsync(() => shipping.GenerateAsync(id, cancellationToken));

    [HttpPost("api/shipments/{id:int}/status")]
    public async Task<IActionResult> StatusAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StatusRequest? request, CancellationToken cancellationToken)
    {
        if (ShipmentStatus.TryFrom(request?.Status ?? "") is not { } status)
        {
            return Refused("Stare necunoscută.");
        }

        return await AttemptAsync(() => shipping.ChangeStatusAsync(id, status, request?.Note ?? "", cancellationToken: cancellationToken));
    }

    [HttpPost("api/shipments/{id:int}/resolve")]
    public async Task<IActionResult> ResolveAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ResolveRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Done is not { } done)
        {
            return Refused("Spune dacă s-a făcut la transportator.");
        }

        return await AttemptAsync(() => shipping.ResolveAsync(id, done, request.Awb ?? "", cancellationToken));
    }

    [HttpGet("api/shipments/{id:int}/events")]
    public async Task<IActionResult> EventsAsync(int id, CancellationToken cancellationToken) =>
        Json(new JsonObject
        {
            ["events"] = new JsonArray([
                .. (await shipping.EventsAsync(id, cancellationToken)).Select(e => (JsonNode?)new JsonObject
                {
                    ["at"] = e.At,
                    ["status"] = e.Status.Title,
                    ["note"] = e.Note,
                    ["source"] = e.Source.Value,
                }),
            ]),
        });

    [HttpPost("api/shipments/track")]
    public async Task<IActionResult> TrackAsync(CancellationToken cancellationToken)
    {
        try
        {
            return Json(new JsonObject { ["changed"] = await shipping.TrackAsync(cancellationToken) });
        }
        catch (GatewayException exception)
        {
            return Refused(exception.Message);
        }
    }

    [HttpGet("shipments/{id:int}/label")]
    public async Task<IActionResult> LabelAsync(int id, CancellationToken cancellationToken)
    {
        LabelFile file;
        try
        {
            file = await shipping.LabelAsync(id, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidTransitionException or GatewayException)
        {
            return StatusCode(StatusCodes.Status422UnprocessableEntity, exception.Message);
        }

        Response.Headers.ContentDisposition = $"inline; filename=\"{file.FileName}\"";

        return File(file.Content.ToArray(), file.ContentType);
    }

    /// <summary>Adresa pe care Innoship trimite stările; tokenul firmei se face la prima cerere.</summary>
    [HttpGet("api/shipments/webhooks")]
    [Authorize(PlatformPermissions.ChangeSettings)]
    public async Task<IActionResult> WebhooksAsync(CancellationToken cancellationToken)
    {
        var token = await secrets.GetAsync(WebhookSecret, cancellationToken);
        if (token is null)
        {
            token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
            await secrets.SetAsync(WebhookSecret, token, cancellationToken);
        }

        return Json(new JsonObject { ["innoship"] = urls.To($"webhooks/innoship/{token}").AbsoluteUri });
    }

    private async Task<IActionResult> AttemptAsync(Func<Task<Shipment>> action)
    {
        Shipment shipment;
        try
        {
            shipment = await action();
        }
        catch (UncertainGatewayException exception)
        {
            return Unanswered(exception.Message);
        }
        catch (Exception exception) when (exception is InvalidTransitionException or GatewayException)
        {
            return Refused(exception.Message);
        }

        return Json(new JsonObject
        {
            ["shipment"] = new JsonObject
            {
                ["id"] = shipment.Id,
                ["order"] = shipment.OrderNumber,
                ["status"] = shipment.Status.Value,
                ["awb"] = shipment.Awb,
                ["trackingUrl"] = shipment.TrackingUrl,
            },
        });
    }

    private ObjectResult Refused(string error) => Problem(detail: error, statusCode: StatusCodes.Status422UnprocessableEntity);

    /// <summary>Transportatorul n-a dat un răspuns clar: pagina se ia din nou de la server (<c>unanswered</c>).</summary>
    private ObjectResult Unanswered(string error)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, StatusCodes.Status422UnprocessableEntity, detail: error);
        problem.Extensions["unanswered"] = true;

        return new ObjectResult(problem) { StatusCode = problem.Status };
    }
}

/// <summary>AWB-ul scris de mână.</summary>
public sealed record AwbRequest(string? Awb);

/// <summary>Starea nouă (o cheie din <see cref="ShipmentStatus"/>) și o notă.</summary>
public sealed record StatusRequest(string? Status, string? Note);

/// <summary>S-a făcut cererea la transportator? Dacă da, cu ce AWB.</summary>
public sealed record ResolveRequest(bool? Done, string? Awb);
