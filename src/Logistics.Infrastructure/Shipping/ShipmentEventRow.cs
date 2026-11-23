using Logistics.Domain.Shipping;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Shipping;

/// <summary>Un pas al unei expedieri (tabela shipment_events); pleacă odată cu ea.</summary>
internal sealed class ShipmentEventRow
{
    public long Id { get; set; }

    public long ShipmentId { get; set; }

    public DateTimeOffset At { get; set; }

    public required string Status { get; set; }

    public string Note { get; set; } = "";

    public required string Source { get; set; }

    public static ShipmentEventRow From(int shipmentId, ShipmentEvent step) => new()
    {
        ShipmentId = shipmentId,
        At = step.At,
        Status = step.Status.Value,
        Note = step.Note,
        Source = step.Source.Value,
    };

    /// <summary>Pasul din domeniu; null pentru o stare pe care aplicația n-o cunoaște.</summary>
    public ShipmentEvent? ToEvent() =>
        ShipmentStatus.TryFrom(Status) is { } status
            // sursa doar se ține minte (nu se arată nicăieri): una necunoscută e „manual”
            ? new ShipmentEvent(At, status, Note, ShipmentEventSource.TryFrom(Source) ?? ShipmentEventSource.Manual)
            : null;

    internal sealed class Table : IEntityTypeConfiguration<ShipmentEventRow>
    {
        public void Configure(EntityTypeBuilder<ShipmentEventRow> step)
        {
            step.ToTable("shipment_events");
            step.Property(row => row.Status).HasMaxLength(20);
            step.Property(row => row.Source).HasMaxLength(20);
            step.HasOne<ShipmentRow>().WithMany().HasForeignKey(row => row.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
