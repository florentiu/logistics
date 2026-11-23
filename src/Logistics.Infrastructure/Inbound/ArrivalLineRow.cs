using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Inbound;

/// <summary>Un produs al unei sosiri (tabela arrival_lines): cât e așteptat, cât a venit și cât e deteriorat.</summary>
internal sealed class ArrivalLineRow
{
    public long Id { get; set; }

    public long ArrivalId { get; set; }

    public short Position { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    public required string Unit { get; set; }

    public decimal Expected { get; set; }

    public decimal? Received { get; set; }

    public decimal Damaged { get; set; }

    internal sealed class Table : IEntityTypeConfiguration<ArrivalLineRow>
    {
        public void Configure(EntityTypeBuilder<ArrivalLineRow> line)
        {
            line.ToTable("arrival_lines");
            line.Property(row => row.Code).HasMaxLength(40);
            line.Property(row => row.Name).HasMaxLength(120);
            line.Property(row => row.Unit).HasMaxLength(10);
            line.Property(row => row.Expected).HasPrecision(12, 3);
            line.Property(row => row.Received).HasPrecision(12, 3);
            line.Property(row => row.Damaged).HasPrecision(12, 3);
            line.HasIndex(row => new { row.ArrivalId, row.Code }).IsUnique();
        }
    }
}
