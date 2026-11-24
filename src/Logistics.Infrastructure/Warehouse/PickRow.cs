using Logistics.Domain.Warehouse;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>
/// O listă de culegere (tabela picks), cu rândurile ei (<see cref="Lines"/>, tabela pick_lines).
/// Fiecare salvare crește <see cref="Version"/>; una peste o versiune veche e refuzată.
/// </summary>
internal sealed class PickRow
{
    public long Id { get; set; }

    public required string OrderNumber { get; set; }

    public required string Client { get; set; }

    public required string Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? PickedAt { get; set; }

    public DateTimeOffset? LoadedAt { get; set; }

    public string Picker { get; set; } = "";

    public int Version { get; set; }

    /// <summary>Rândurile sunt în ordinea unui traseu ales (<see cref="Pick.Routed"/>).</summary>
    public bool Routed { get; set; }

    public List<PickLineRow> Lines { get; set; } = [];

    /// <summary>Rândul listei, cu liniile în ordinea lor; id-ul și versiunea sunt ale listei (0 pentru una nouă).</summary>
    public static PickRow From(Pick pick) => new()
    {
        Id = pick.Id ?? 0,
        OrderNumber = pick.OrderNumber,
        Client = pick.Client,
        Status = pick.Status.Value,
        CreatedAt = pick.CreatedAt,
        PickedAt = pick.PickedAt,
        LoadedAt = pick.LoadedAt,
        Picker = pick.Picker,
        Version = pick.Version,
        Routed = pick.Routed,
        Lines = [.. pick.Lines.Select((line, index) => new PickLineRow
        {
            PickId = pick.Id ?? 0,
            Position = checked((short)(index + 1)),
            Sku = line.Sku,
            Name = line.Name,
            Unit = line.Unit,
            Quantity = line.Quantity,
            Location = line.Location,
            Picked = line.Picked,
        })],
    };

    /// <summary>Lista din domeniu; null pentru o stare pe care aplicația n-o cunoaște.</summary>
    public Pick? ToPick() =>
        PickStatus.TryFrom(Status) is { } status
            ? new Pick(
                checked((int)Id),
                OrderNumber,
                Client,
                status,
                [.. Lines.OrderBy(line => line.Position).Select(line => new PickLine(line.Sku, line.Name, line.Unit, line.Quantity, line.Location, line.Picked))],
                CreatedAt,
                PickedAt,
                LoadedAt,
                Picker,
                Version,
                Routed)
            : null;

    internal sealed class Table : IEntityTypeConfiguration<PickRow>
    {
        public void Configure(EntityTypeBuilder<PickRow> pick)
        {
            pick.ToTable("picks");
            pick.Property(row => row.OrderNumber).HasMaxLength(20);
            pick.Property(row => row.Client).HasMaxLength(120);
            pick.Property(row => row.Status).HasMaxLength(20);
            pick.Property(row => row.Version).IsConcurrencyToken();
            pick.HasMany(row => row.Lines).WithOne().HasForeignKey(line => line.PickId).OnDelete(DeleteBehavior.Cascade);
            pick.HasIndex(row => row.OrderNumber).IsUnique();
            pick.HasIndex(row => row.Status);
        }
    }
}
