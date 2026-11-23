using Logistics.Domain.Shipping;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Shipping;

/// <summary>
/// O expediere (tabela shipments). Fiecare salvare crește <see cref="Version"/>; una peste o
/// versiune veche e refuzată.
/// </summary>
/// <remarks>
/// Cererea către transportator (<see cref="CarrierRequest"/>: generarea AWB-ului sau anularea
/// lui) e pornită și încă fără rezultat salvat. Cât există, expedierea nu primește altă cerere.
/// Rămâne doar când transportatorul n-a dat un răspuns clar (<see cref="CarrierRequestUnknown"/>)
/// sau când aplicația a căzut între apel și salvare; atunci o lămurește omul, după ce verifică la
/// transportator. Regula din bază: o cerere are mereu felul, ora și omul ei.
/// </remarks>
internal sealed class ShipmentRow
{
    public long Id { get; set; }

    public required string OrderNumber { get; set; }

    public DateOnly PlanDate { get; set; }

    public required string CarrierId { get; set; }

    public required string Status { get; set; }

    public string? Awb { get; set; }

    public int Parcels { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public string? TrackingUrl { get; set; }

    public string? ExternalRef { get; set; }

    public string? CarrierRequest { get; set; }

    public DateTimeOffset? CarrierRequestAt { get; set; }

    public string? CarrierRequestBy { get; set; }

    public bool CarrierRequestUnknown { get; set; }

    public int Version { get; set; }

    /// <summary>Rândul expedierii; id-ul și versiunea sunt ale ei (0 pentru una nouă).</summary>
    public static ShipmentRow From(Shipment shipment) => new()
    {
        Id = shipment.Id ?? 0,
        OrderNumber = shipment.OrderNumber,
        PlanDate = shipment.PlanDate,
        CarrierId = shipment.CarrierId,
        Status = shipment.Status.Value,
        Awb = shipment.Awb,
        Parcels = shipment.Parcels,
        CreatedAt = shipment.CreatedAt,
        UpdatedAt = shipment.UpdatedAt,
        TrackingUrl = shipment.TrackingUrl,
        ExternalRef = shipment.ExternalRef,
        CarrierRequest = shipment.Pending?.Kind.Value,
        CarrierRequestAt = shipment.Pending?.At,
        CarrierRequestBy = shipment.Pending?.By,
        CarrierRequestUnknown = shipment.Pending?.Unknown ?? false,
        Version = shipment.Version,
    };

    /// <summary>Expedierea din domeniu; null pentru o stare pe care aplicația n-o cunoaște.</summary>
    public Shipment? ToShipment() => ToRecord().ToShipment();

    /// <summary>Expedierea cum o arată lista paginii Expedieri, cu clientul și localitatea comenzii, dacă mai există comanda.</summary>
    public ShipmentRecord ToRecord(string? client = null, string? city = null, string? county = null) => new()
    {
        Id = Id,
        OrderNumber = OrderNumber,
        PlanDate = PlanDate,
        CarrierId = CarrierId,
        Status = Status,
        Awb = Awb,
        Parcels = Parcels,
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt,
        TrackingUrl = TrackingUrl,
        ExternalRef = ExternalRef,
        CarrierRequest = CarrierRequest,
        CarrierRequestAt = CarrierRequestAt,
        CarrierRequestBy = CarrierRequestBy,
        CarrierRequestUnknown = CarrierRequestUnknown,
        Version = Version,
        Client = client,
        City = city,
        County = county,
    };

    internal sealed class Table : IEntityTypeConfiguration<ShipmentRow>
    {
        public void Configure(EntityTypeBuilder<ShipmentRow> shipment)
        {
            shipment.ToTable("shipments", table => table.HasCheckConstraint(
                "CK_shipments_carrier_request",
                "(carrier_request IS NULL AND carrier_request_at IS NULL AND carrier_request_by IS NULL)"
                    + " OR (carrier_request IN ('book', 'cancel') AND carrier_request_at IS NOT NULL AND carrier_request_by IS NOT NULL)"));
            shipment.Property(row => row.OrderNumber).HasMaxLength(30);
            shipment.Property(row => row.CarrierId).HasMaxLength(30);
            shipment.Property(row => row.Status).HasMaxLength(20);
            shipment.Property(row => row.Awb).HasMaxLength(40);
            shipment.Property(row => row.ExternalRef).HasMaxLength(60);
            shipment.Property(row => row.CarrierRequest).HasMaxLength(10);
            shipment.Property(row => row.Version).IsConcurrencyToken();
            shipment.HasIndex(row => row.Awb);
            shipment.HasIndex(row => row.OrderNumber);
            shipment.HasIndex(row => row.Status);
            shipment.HasIndex(row => row.UpdatedAt);
        }
    }
}
