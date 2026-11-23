using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>Un rând al unei liste de culegere (tabela pick_lines): ce, cât, de unde și cât s-a cules.</summary>
internal sealed class PickLineRow
{
    public long Id { get; set; }

    public long PickId { get; set; }

    public short Position { get; set; }

    public required string Sku { get; set; }

    public required string Name { get; set; }

    public required string Unit { get; set; }

    public decimal Quantity { get; set; }

    public string? Location { get; set; }

    public decimal? Picked { get; set; }

    internal sealed class Table : IEntityTypeConfiguration<PickLineRow>
    {
        public void Configure(EntityTypeBuilder<PickLineRow> line)
        {
            line.ToTable("pick_lines");
            line.Property(row => row.Sku).HasMaxLength(40);
            line.Property(row => row.Name).HasMaxLength(120);
            line.Property(row => row.Unit).HasMaxLength(10);
            line.Property(row => row.Quantity).HasPrecision(14, 3);
            line.Property(row => row.Location).HasMaxLength(20);
            line.Property(row => row.Picked).HasPrecision(14, 3);
        }
    }
}
