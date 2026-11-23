namespace Logistics.Domain.Shipping;

/// <summary>
/// O expediere cum o arată lista paginii Expedieri (<see cref="IShipmentSearch"/>): starea și
/// cererea către transportator ca text, și clientul și localitatea comenzii, dacă mai există
/// comanda. Expedierea din domeniu e <see cref="ToShipment"/>.
/// </summary>
public sealed record ShipmentRecord
{
    public long Id { get; init; }

    public required string OrderNumber { get; init; }

    public DateOnly PlanDate { get; init; }

    public required string CarrierId { get; init; }

    public required string Status { get; init; }

    public string? Awb { get; init; }

    public int Parcels { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }

    public string? TrackingUrl { get; init; }

    public string? ExternalRef { get; init; }

    public string? CarrierRequest { get; init; }

    public DateTimeOffset? CarrierRequestAt { get; init; }

    public string? CarrierRequestBy { get; init; }

    public bool CarrierRequestUnknown { get; init; }

    public int Version { get; init; }

    public string? Client { get; init; }

    public string? City { get; init; }

    public string? County { get; init; }

    /// <summary>Cererea către transportator care așteaptă rezultatul, dacă e una.</summary>
    public CarrierRequest? Pending =>
        CarrierRequestKind.TryFrom(CarrierRequest ?? "") is { } kind && CarrierRequestAt is { } at && CarrierRequestBy is { } by
            ? new CarrierRequest(kind, at, by, CarrierRequestUnknown)
            : null;

    /// <summary>Expedierea din domeniu; null pentru o stare pe care aplicația n-o cunoaște.</summary>
    public Shipment? ToShipment() =>
        ShipmentStatus.TryFrom(Status) is { } status
            ? new Shipment(checked((int)Id), OrderNumber, PlanDate, CarrierId, status, Awb, Parcels, CreatedAt, UpdatedAt, TrackingUrl, ExternalRef, Pending, Version)
            : null;
}
