using Logistics.Platform.Modules;
using Logistics.Shipping.Domain;
using Logistics.Shipping.Domain.Gateway;

namespace Logistics.Shipping.Infrastructure;

/// <summary>
/// Întreabă transportatorii unde au ajuns coletele cu AWB, dacă modulul Expedieri e pornit:
/// periodic, în aplicație (<see cref="ShipmentTracking"/>), sau din terminal
/// (<c>shipments track</c>). Un transportator care nu răspunde e întrebat din nou data viitoare.
/// </summary>
public sealed class ShipmentTracker(EnabledModules modules, ShippingService shipping)
{
    public async Task<TrackingOutcome> TrackAsync(CancellationToken cancellationToken = default)
    {
        if (!await modules.IsEnabledAsync("shipping", cancellationToken).ConfigureAwait(false))
        {
            return new(TrackingResult.ModuleDisabled, "Modulul Expedieri e oprit.");
        }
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
    ModuleDisabled,
    Tracked,
    CarrierUnavailable,
}

/// <summary>Ce a ieșit dintr-o urmărire, și mesajul pentru om.</summary>
public sealed record TrackingOutcome(TrackingResult Result, string Message);
