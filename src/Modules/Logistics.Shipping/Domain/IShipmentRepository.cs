namespace Logistics.Shipping.Domain;

/// <summary>Expedierile și pașii lor. Ce nu se mai poate citi (o stare veche) se lasă deoparte.</summary>
public interface IShipmentRepository
{
    Task<Shipment?> FindAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Expedierile care nu sunt anulate ale comenzilor date (cel mult una pe comandă), după numărul comenzii.</summary>
    Task<IReadOnlyDictionary<string, Shipment>> ActiveForAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default);

    Task<Shipment?> FindByAwbAsync(string awb, CancellationToken cancellationToken = default);

    /// <summary>Cele cu AWB care nu au ajuns într-o stare finală (de urmărit).</summary>
    Task<IReadOnlyList<Shipment>> InProgressAsync(CancellationToken cancellationToken = default);

    /// <summary>Salvează și o întoarce cu id (una nouă îl primește acum) și cu versiunea următoare.</summary>
    /// <exception cref="Kernel.ConcurrentChangeException">
    /// Expedierea din bază nu mai e la versiunea <see cref="Shipment.Version"/>: altcineva a
    /// salvat-o între timp. Nu se salvează nimic.
    /// </exception>
    Task<Shipment> SaveAsync(Shipment shipment, CancellationToken cancellationToken = default);

    Task AddEventAsync(int shipmentId, ShipmentEvent shipmentEvent, CancellationToken cancellationToken = default);

    /// <summary>Pașii unei expedieri, de la primul la ultimul.</summary>
    Task<IReadOnlyList<ShipmentEvent>> EventsAsync(int shipmentId, CancellationToken cancellationToken = default);

    /// <summary>Stare → câte expedieri (stările fără expedieri pot lipsi).</summary>
    Task<IReadOnlyDictionary<ShipmentStatus, int>> CountsAsync(CancellationToken cancellationToken = default);
}
