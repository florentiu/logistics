using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>
/// O configurație a depozitului (tabela warehouse_layouts): ciorna (<see cref="Number"/> 0, una
/// singură) sau o versiune publicată (1, 2, 3 …, păstrate toate). Documentul e text json
/// (<c>WarehouseLayout</c>); ciorna are o revizie care crește la fiecare salvare.
/// </summary>
internal sealed class LayoutRow
{
    public const int DraftNumber = 0;

    public long Id { get; set; }

    /// <summary>0 = ciorna; altfel numărul versiunii publicate.</summary>
    public int Number { get; set; }

    public required string Document { get; set; }

    /// <summary>De câte ori s-a salvat (ciorna); o salvare peste o revizie veche e refuzată.</summary>
    public int Revision { get; set; }

    /// <summary>Câte locații de raft are configurația.</summary>
    public int Locations { get; set; }

    public DateTimeOffset SavedAt { get; set; }

    public required string SavedBy { get; set; }

    internal sealed class Table : IEntityTypeConfiguration<LayoutRow>
    {
        public void Configure(EntityTypeBuilder<LayoutRow> layout)
        {
            layout.ToTable("warehouse_layouts");
            layout.HasIndex(row => row.Number).IsUnique();
            layout.Property(row => row.Revision).IsConcurrencyToken();
            layout.Property(row => row.SavedBy).HasMaxLength(200);
        }
    }
}
