using Logistics.Inbound.Domain;
using Logistics.Platform.Modules;
using Logistics.Warehouse.Domain;

namespace Logistics.Warehouse.Infrastructure;

/// <summary>
/// Observatorul înscris la sosiri: la recepție, marfa bună intră în stoc (în zona de
/// recepție), dar numai dacă modulul Depozit e pornit.
/// </summary>
public sealed class StockOnReceipt(EnabledModules modules, WarehouseService warehouse) : IReceiptObserver
{
    public async Task ReceivedAsync(Arrival arrival, CancellationToken cancellationToken = default)
    {
        if (await modules.IsEnabledAsync("warehouse", cancellationToken).ConfigureAwait(false))
        {
            await warehouse.ReceiveAsync(arrival, cancellationToken).ConfigureAwait(false);
        }
    }
}
