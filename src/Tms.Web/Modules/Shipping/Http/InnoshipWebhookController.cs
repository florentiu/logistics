using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tms.Shared;
using Tms.Shipping;
using Tms.Shipping.Innoship;

namespace Tms.Web.Modules.Shipping.Http;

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
            using var body = await JsonDocument.ParseAsync(Request.Body, cancellationToken: cancellationToken);
            items = body.RootElement.ValueKind == JsonValueKind.Array
                ? DocumentJson.Read<List<InnoshipTracking>>(body.RootElement)
                : [DocumentJson.Read<InnoshipTracking>(body.RootElement)]; // o singură expediere
        }
        catch (JsonException)
        {
            return Problem(detail: "Corpul nu are forma stărilor Innoship.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Json(new JsonObject { ["changed"] = await shipping.ApplyAsync(InnoshipGateway.UpdatesFrom(items), cancellationToken) });
    }
}
