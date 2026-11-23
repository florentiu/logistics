using System.Text.Json.Nodes;
using Logistics.Domain.Shipping.Gateway;

namespace Logistics.Infrastructure.Innoship;

/// <summary>Ce trimite Innoship la webhook (pagina <c>webhooks/innoship/{token}</c>), citit ca stări noi ale expedierilor.</summary>
public static class InnoshipWebhook
{
    /// <summary>O listă de expedieri sau una singură; cele cu alt fel de câmpuri se lasă deoparte.</summary>
    public static IReadOnlyList<TrackingUpdate> UpdatesFrom(JsonNode body) =>
        InnoshipGateway.UpdatesFrom(InnoshipGateway.TrackingFrom(body));
}
