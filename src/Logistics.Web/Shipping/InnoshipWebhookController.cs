using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Domain.Shipping;
using Logistics.Domain.Shipping.Gateway;
using Logistics.Infrastructure.Innoship;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Shipping;

/// <summary>
/// <c>POST /webhooks/innoship/{token}</c>: Innoship trimite stările expedierilor (o listă, ca la
/// urmărire, sau una singură), fără sesiune, deci fără regula Origin-ului aplicației (FrontendOrigin):
/// tokenul din adresă e al firmei (secretul „webhook.innoship”); cu altul, 404.
/// </summary>
[AllowAnonymous]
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

        IReadOnlyList<TrackingUpdate> updates;
        try
        {
            updates = await JsonNode.ParseAsync(Request.Body, cancellationToken: cancellationToken) is { } body ? InnoshipWebhook.UpdatesFrom(body) : [];
        }
        catch (JsonException)
        {
            return Problem(detail: "Corpul nu e JSON.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Json(new JsonObject { ["changed"] = await shipping.ApplyAsync(updates, cancellationToken) });
    }
}
