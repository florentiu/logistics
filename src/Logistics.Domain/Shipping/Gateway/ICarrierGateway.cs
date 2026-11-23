namespace Logistics.Domain.Shipping.Gateway;

/// <summary>
/// Integrarea cu un transportator (Strategy): generează AWB-ul, dă eticheta, îl anulează și
/// spune unde au ajuns coletele. Fiecare integrare (Innoship, un curier cu API propriu) e o
/// clasă care face asta; restul aplicației nu se schimbă. Erorile transportatorului ajung ca
/// <see cref="GatewayException"/>, cu un mesaj pentru oameni.
/// </summary>
public interface ICarrierGateway
{
    Task<Booking> BookAsync(ShipmentRequest request, CancellationToken cancellationToken = default);

    Task<LabelFile> LabelAsync(Shipment shipment, CancellationToken cancellationToken = default);

    Task CancelAsync(Shipment shipment, CancellationToken cancellationToken = default);

    /// <summary>Unde au ajuns expedierile date (cele cu AWB), traduse în stările noastre.</summary>
    Task<IReadOnlyList<TrackingUpdate>> TrackAsync(IReadOnlyList<Shipment> shipments, CancellationToken cancellationToken = default);
}
