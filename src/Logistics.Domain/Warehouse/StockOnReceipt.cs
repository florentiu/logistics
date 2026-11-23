using Logistics.Domain.Inbound;

namespace Logistics.Domain.Warehouse;

/// <summary>Observatorul înscris la sosiri: la recepție, marfa bună intră în stoc (în zona de recepție).</summary>
public sealed class StockOnReceipt(WarehouseService warehouse) : IReceiptObserver
{
    public Task ReceivedAsync(Arrival arrival, CancellationToken cancellationToken = default) =>
        warehouse.ReceiveAsync(arrival, cancellationToken);
}
