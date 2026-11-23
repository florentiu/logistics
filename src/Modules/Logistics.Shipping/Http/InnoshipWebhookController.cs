using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Kernel;
using Logistics.Shipping.Domain;
using Logistics.Shipping.Domain.Innoship;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Shipping.Http;

/// <summary>
/// <c>POST /webhooks/innoship/{token}</c>: Innoship trimite stările expedierilor (o listă, ca la
/// urmărire, sau una singură). Fără sesiune și fără tokenul antiforgery: tokenul din adresă e al firmei
/// (secretul „webhook.innoship”); cu altul, 404.
/// </summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[ApiController]
public sealed class InnoshipWebhookController(ISecrets secrets, ShippingService shipping) : Controller
{
    [HttpPost("webhooks/innoship/{token}")]
    public async Task<IActionResult> ReceiveAsync(string token, CancellationToken cancellationToken)
    {
        var expected = await secrets.GetAsync(ShipmentsApiController.WebhookSecret, cancellationToken);
        if (expected is null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(token)))
        {
            return Problem(detail: "Pagina nu există.", statusCode: StatusCodes.Status404NotFound);
        }

        IReadOnlyList<InnoshipTracking> items;
        try
        {
            // o listă de expedieri sau una singură; cele cu alt fel de câmpuri se lasă deoparte
            items = await JsonNode.ParseAsync(Request.Body, cancellationToken: cancellationToken) is { } body ? InnoshipGateway.TrackingFrom(body) : [];
        }
        catch (JsonException)
        {
            return Problem(detail: "Corpul nu e JSON.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Json(new JsonObject { ["changed"] = await shipping.ApplyAsync(InnoshipGateway.UpdatesFrom(items), cancellationToken) });
    }
}
