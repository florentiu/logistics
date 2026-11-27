using System.Security.Cryptography;
using Logistics.Domain.Shared;
using Logistics.Domain.Shipping;
using Logistics.Domain.Shipping.Gateway;
using Logistics.Web.Accounts;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Shipping;

/// <summary>
/// <code>
/// PUT  /api/shipments/{id}/awb        {awb}            AWB scris de mână (De expediat → AWB generat)
/// POST /api/shipments/{id}/generate                    AWB generat de integrarea transportatorului
/// POST /api/shipments/{id}/status     {status, note}   altă stare, dacă drumul e permis
/// POST /api/shipments/{id}/resolve    {done, awb}      lămurește o cerere la transportator rămasă fără rezultat
/// GET  /api/shipments/{id}/events                      pașii expedierii
/// GET  /api/shipments/{id}/label                       eticheta PDF, de la transportator
/// POST /api/shipments/track                            întreabă transportatorii unde au ajuns coletele
/// GET  /api/shipments/webhooks                         adresele de webhook ale firmei (doar admin)
/// </code>
/// Lista e în <see cref="ShipmentListApiController"/>. Un refuz e 422 (ProblemDetails, cu mesajul în
/// <c>detail</c>). Când transportatorul n-a dat un răspuns clar, e tot 422, cu <c>unanswered: true</c>:
/// cererea a rămas pe expediere, de lămurit.
/// </summary>
[ApiController]
public sealed class ShipmentsApiController(ShippingService shipping, ISecrets secrets, IUrlGenerator urls) : ControllerBase
{
    /// <summary>Numele secretului cu tokenul webhook-ului Innoship.</summary>
    public const string WebhookSecret = "webhook.innoship";

    [HttpPut("api/shipments/{id:int}/awb")]
    [Produces("application/json")]
    [ProducesResponseType<ShipmentChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public Task<ActionResult<ShipmentChangeResponse>> AwbAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AwbRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => shipping.BookAsync(id, request?.Awb ?? "", cancellationToken));

    [HttpPost("api/shipments/{id:int}/generate")]
    [Produces("application/json")]
    [ProducesResponseType<ShipmentChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public Task<ActionResult<ShipmentChangeResponse>> GenerateAsync(int id, CancellationToken cancellationToken) =>
        AttemptAsync(() => shipping.GenerateAsync(id, cancellationToken));

    [HttpPost("api/shipments/{id:int}/status")]
    [Produces("application/json")]
    [ProducesResponseType<ShipmentChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ShipmentChangeResponse>> StatusAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StatusRequest? request, CancellationToken cancellationToken)
    {
        if (ShipmentStatus.TryFrom(request?.Status ?? "") is not { } status)
        {
            return Refused("Stare necunoscută.");
        }

        return await AttemptAsync(() => shipping.ChangeStatusAsync(id, status, request?.Note ?? "", cancellationToken: cancellationToken));
    }

    [HttpPost("api/shipments/{id:int}/resolve")]
    [Produces("application/json")]
    [ProducesResponseType<ShipmentChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ShipmentChangeResponse>> ResolveAsync(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ShipmentResolveRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Done is not { } done)
        {
            return Refused("Spune dacă s-a făcut la transportator.");
        }

        return await AttemptAsync(() => shipping.ResolveAsync(id, done, request.Awb ?? "", cancellationToken));
    }

    [HttpGet("api/shipments/{id:int}/events")]
    [Produces("application/json")]
    [ProducesResponseType<ShipmentEventsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ShipmentEventsResponse> EventsAsync(int id, CancellationToken cancellationToken) =>
        new([.. (await shipping.EventsAsync(id, cancellationToken)).Select(e => new ShipmentEventEntry(e.At, e.Status.Title, e.Note, e.Source.Value))]);

    /// <summary>Un fișier de deschis, nu JSON: nu e în contractul aplicației React.</summary>
    [HttpGet("api/shipments/{id:int}/label")]
    [ApiExplorerSettings(IgnoreApi = true)]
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

    [HttpPost("api/shipments/track")]
    [Produces("application/json")]
    [ProducesResponseType<TrackResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TrackResponse>> TrackAsync(CancellationToken cancellationToken)
    {
        try
        {
            return new TrackResponse(await shipping.TrackAsync(cancellationToken));
        }
        catch (GatewayException exception)
        {
            return Refused(exception.Message);
        }
    }

    /// <summary>Adresa pe care Innoship trimite stările; tokenul firmei se face la prima cerere.</summary>
    [HttpGet("api/shipments/webhooks")]
    [Authorize(Permissions.ChangeSettings)]
    [Produces("application/json")]
    [ProducesResponseType<WebhooksResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<WebhooksResponse> WebhooksAsync(CancellationToken cancellationToken)
    {
        var token = await secrets.GetAsync(WebhookSecret, cancellationToken);
        if (token is null)
        {
            token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
            await secrets.SetAsync(WebhookSecret, token, cancellationToken);
        }

        return new WebhooksResponse(urls.To($"webhooks/innoship/{token}").AbsoluteUri);
    }

    private async Task<ActionResult<ShipmentChangeResponse>> AttemptAsync(Func<Task<Shipment>> action)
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

        return new ShipmentChangeResponse(new ShipmentChange(shipment.Id, shipment.OrderNumber, shipment.Status.Value, shipment.Awb, shipment.TrackingUrl));
    }

    private ObjectResult Refused(string error) => Problem(detail: error, statusCode: StatusCodes.Status422UnprocessableEntity);

    /// <summary>Transportatorul n-a dat un răspuns clar: cererea a rămas pe expediere (<c>unanswered</c>).</summary>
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
public sealed record ShipmentResolveRequest(bool? Done, string? Awb);

/// <summary>Expedierea, după pas.</summary>
public sealed record ShipmentChangeResponse(ShipmentChange Shipment);

/// <summary>Expedierea după un pas: comanda, starea (cheia), AWB-ul și adresa de urmărire.</summary>
public sealed record ShipmentChange(int? Id, string Order, string Status, string? Awb, string? TrackingUrl);

/// <summary>Pașii expedierii, în ordine.</summary>
public sealed record ShipmentEventsResponse(IReadOnlyList<ShipmentEventEntry> Events);

/// <summary>Un pas: când, starea (numele), nota și de unde a venit (<c>manual</c>, <c>plan</c>, <c>carrier</c>).</summary>
public sealed record ShipmentEventEntry(DateTimeOffset At, string Status, string Note, string Source);

/// <summary>Câte expedieri și-au schimbat starea.</summary>
public sealed record TrackResponse(int Changed);

/// <summary>Adresa webhook-ului Innoship al firmei.</summary>
public sealed record WebhooksResponse(string Innoship);
