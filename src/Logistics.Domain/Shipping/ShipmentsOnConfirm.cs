using Logistics.Domain.Planning;

namespace Logistics.Domain.Shipping;

/// <summary>Observatorul înscris la planificare: la confirmarea planului face expedierile.</summary>
public sealed class ShipmentsOnConfirm(ShippingService shipping) : IPlanObserver
{
    public Task ConfirmedAsync(DayPlan day, CancellationToken cancellationToken = default) =>
        shipping.ConfirmedAsync(day, cancellationToken);
}
