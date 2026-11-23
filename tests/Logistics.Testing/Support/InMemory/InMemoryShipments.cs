using Logistics.Domain.Shipping;

namespace Logistics.Tests.Support.InMemory;

public sealed class InMemoryShipments : IShipmentRepository
{
    private readonly OrderedDictionary<int, Shipment> shipments = [];
    private readonly Dictionary<int, List<ShipmentEvent>> events = [];

    /// <summary>Toate, în ordinea în care au apărut.</summary>
    public IReadOnlyList<Shipment> All => [.. shipments.Values];

    public Task<Shipment?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult(shipments.GetValueOrDefault(id));

    public Task<IReadOnlyDictionary<string, Shipment>> ActiveForAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default)
    {
        var found = new OrderedDictionary<string, Shipment>();
        foreach (var shipment in shipments.Values.Where(s => s.Status != ShipmentStatus.Cancelled && orderNumbers.Contains(s.OrderNumber)))
        {
            found[shipment.OrderNumber] = shipment;
        }

        return Task.FromResult<IReadOnlyDictionary<string, Shipment>>(found);
    }

    public Task<Shipment?> FindByAwbAsync(string awb, CancellationToken cancellationToken = default) =>
        Task.FromResult(shipments.Values.FirstOrDefault(s => s.Awb == awb));

    public Task<IReadOnlyList<Shipment>> InProgressAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Shipment>>([.. shipments.Values.Where(s => s.Awb is not null && !s.Status.IsFinal)]);

    /// <summary>Ca în bază: versiunea următoare, iar peste o versiune veche, refuz.</summary>
    public Task<Shipment> SaveAsync(Shipment shipment, CancellationToken cancellationToken = default)
    {
        if (shipment.Id is { } id && (!shipments.TryGetValue(id, out var stored) || stored.Version != shipment.Version))
        {
            throw shipment.ChangedMeanwhile();
        }
        var saved = shipment with { Id = shipment.Id ?? shipments.Count + 1, Version = shipment.Version + 1 };
        shipments[saved.Id!.Value] = saved;

        return Task.FromResult(saved);
    }

    public Task AddEventAsync(int shipmentId, ShipmentEvent shipmentEvent, CancellationToken cancellationToken = default)
    {
        if (!events.TryGetValue(shipmentId, out var list))
        {
            events[shipmentId] = list = [];
        }
        list.Add(shipmentEvent);

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ShipmentEvent>> EventsAsync(int shipmentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ShipmentEvent>>([.. events.GetValueOrDefault(shipmentId) ?? []]);

    public Task<IReadOnlyDictionary<ShipmentStatus, int>> CountsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<ShipmentStatus, int>>(shipments.Values.CountBy(s => s.Status).ToDictionary());
}
