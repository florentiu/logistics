using Logistics.Domain.Containers;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Containers;

/// <summary>Un eveniment al unui container (tabela container_events), al câtelea în ordinea orelor; pleacă odată cu el.</summary>
internal sealed class ContainerEventRow
{
    public long Id { get; set; }

    public long ContainerId { get; set; }

    public int Position { get; set; }

    public DateTimeOffset At { get; set; }

    public required string Kind { get; set; }

    public bool Actual { get; set; }

    public string? PortCode { get; set; }

    public string? PortName { get; set; }

    public double? PortLat { get; set; }

    public double? PortLng { get; set; }

    public string? VesselName { get; set; }

    public string? VesselImo { get; set; }

    public string? Voyage { get; set; }

    public string Description { get; set; } = "";

    public static ContainerEventRow From(int containerId, int position, ContainerEvent item) => new()
    {
        ContainerId = containerId,
        Position = position,
        At = item.At,
        Kind = item.Kind.ToString(),
        Actual = item.Actual,
        PortCode = item.Port?.Code,
        PortName = item.Port?.Name,
        PortLat = item.Port?.Location?.Lat,
        PortLng = item.Port?.Location?.Lng,
        VesselName = item.Vessel?.Name,
        VesselImo = item.Vessel?.Imo,
        Voyage = item.Voyage,
        Description = item.Description,
    };

    public ContainerEvent ToEvent() => new(
        At,
        Enum.TryParse<ContainerEventKind>(Kind, out var kind) ? kind : ContainerEventKind.Other,
        Actual,
        ContainerRow.Place(PortCode, PortName, PortLat, PortLng),
        VesselName is null ? null : new Vessel(VesselName, VesselImo),
        Voyage,
        Description);

    internal sealed class Table : IEntityTypeConfiguration<ContainerEventRow>
    {
        public void Configure(EntityTypeBuilder<ContainerEventRow> item)
        {
            item.ToTable("container_events");
            item.Property(row => row.Kind).HasMaxLength(20);
            item.HasOne<ContainerRow>().WithMany().HasForeignKey(row => row.ContainerId).OnDelete(DeleteBehavior.Cascade);
            item.HasIndex(row => new { row.ContainerId, row.Position });
        }
    }
}
