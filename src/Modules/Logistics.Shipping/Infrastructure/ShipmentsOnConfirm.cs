using Logistics.Planning.Domain;
using Logistics.Platform.Modules;
using Logistics.Shipping.Domain;

namespace Logistics.Shipping.Infrastructure;

/// <summary>
/// Observatorul înscris la planificare: la confirmarea planului face expedierile, dar numai
/// dacă modulul Expedieri e pornit.
/// </summary>
public sealed class ShipmentsOnConfirm(EnabledModules modules, ShippingService shipping) : IPlanObserver
{
    public async Task ConfirmedAsync(DayPlan day, CancellationToken cancellationToken = default)
    {
        if (await modules.IsEnabledAsync("shipping", cancellationToken).ConfigureAwait(false))
        {
            await shipping.ConfirmedAsync(day, cancellationToken).ConfigureAwait(false);
        }
    }
}
