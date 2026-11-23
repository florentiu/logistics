using Logistics.Domain.Shipping.Gateway;

namespace Logistics.Domain.Shipping;

/// <summary>
/// Întreabă transportatorii unde au ajuns coletele cu AWB: periodic, în aplicație
/// (<c>ShipmentTracking</c>, în infrastructură), sau din terminal
/// (<c>shipments track</c>). Un transportator care nu răspunde e întrebat din nou data viitoare.
/// </summary>
public sealed class ShipmentTracker(ShippingService shipping)
{
    public async Task<TrackingOutcome> TrackAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var changed = await shipping.TrackAsync(cancellationToken).ConfigureAwait(false);

            return new(TrackingResult.Tracked, $"{changed} expedieri cu stare nouă");
        }
        catch (GatewayException exception)
        {
            return new(TrackingResult.CarrierUnavailable, exception.Message);
        }
    }
}

public enum TrackingResult
{
    Tracked,
    CarrierUnavailable,
}

/// <summary>Ce a ieșit dintr-o urmărire, și mesajul pentru om.</summary>
public sealed record TrackingOutcome(TrackingResult Result, string Message);
