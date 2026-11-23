using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>
/// Un lot (tabela stock): marfa unui produs dintr-o locație, intrată în depozit la aceeași oră
/// (<see cref="Since"/> = ora recepției), ca să se culeagă întâi marfa cea mai veche.
/// </summary>
/// <remarks>
/// Stocul nu e niciodată negativ: <see cref="DbWarehouseRepository"/> refuză mișcarea și șterge
/// loturile ajunse la zero; regula din bază (cantitatea e pozitivă) e ultima apărare. Cantitatea
/// e și semnul versiunii: un lot schimbat de altcineva între citire și salvare nu se suprascrie.
/// </remarks>
internal sealed class StockRow
{
    public long Id { get; set; }

    public required string Location { get; set; }

    public required string ProductCode { get; set; }

    public required string ProductName { get; set; }

    public required string Unit { get; set; }

    public decimal Quantity { get; set; }

    public DateTimeOffset Since { get; set; }

    internal sealed class Table : IEntityTypeConfiguration<StockRow>
    {
        public void Configure(EntityTypeBuilder<StockRow> lot)
        {
            lot.ToTable("stock", table => table.HasCheckConstraint("CK_stock_quantity_positive", "quantity > 0"));
            lot.Property(row => row.Location).HasMaxLength(20);
            lot.Property(row => row.ProductCode).HasMaxLength(40);
            lot.Property(row => row.ProductName).HasMaxLength(120);
            lot.Property(row => row.Unit).HasMaxLength(10);
            lot.Property(row => row.Quantity).HasPrecision(14, 3).IsConcurrencyToken();
            lot.HasIndex(row => new { row.Location, row.ProductCode, row.Since }).IsUnique();
            lot.HasIndex(row => row.ProductCode);
        }
    }
}
