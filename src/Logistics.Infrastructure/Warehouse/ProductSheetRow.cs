using Logistics.Domain.Warehouse.Products;
using Logistics.Domain.Warehouse.Rotation;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>
/// Fișa unui produs (tabela product_sheets), după cod: paletul plin (laturile în mm, greutatea în kg),
/// câte bucăți sunt pe el și dacă se stivuiește.
/// </summary>
internal sealed class ProductSheetRow
{
    public required string Code { get; set; }

    public required string Name { get; set; }

    public required string Unit { get; set; }

    public int? PalletLength { get; set; }

    public int? PalletWidth { get; set; }

    public int? PalletHeight { get; set; }

    public decimal? PalletWeight { get; set; }

    public int? PerPallet { get; set; }

    public bool? Stackable { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public string? UpdatedBy { get; set; }

    /// <summary>Cheia regulii de rotație a stocului; null: cea implicită din Setări.</summary>
    public string? Rotation { get; set; }

    public static ProductSheetRow From(ProductSheet sheet) => new()
    {
        Code = sheet.Code,
        Name = sheet.Name,
        Unit = sheet.Unit,
        PalletLength = sheet.PalletLength,
        PalletWidth = sheet.PalletWidth,
        PalletHeight = sheet.PalletHeight,
        PalletWeight = sheet.PalletWeight,
        PerPallet = sheet.PerPallet,
        Stackable = sheet.Stackable,
        UpdatedAt = sheet.UpdatedAt,
        UpdatedBy = sheet.UpdatedBy,
        Rotation = sheet.Rotation,
    };

    public void Update(ProductSheet sheet)
    {
        Name = sheet.Name;
        Unit = sheet.Unit;
        PalletLength = sheet.PalletLength;
        PalletWidth = sheet.PalletWidth;
        PalletHeight = sheet.PalletHeight;
        PalletWeight = sheet.PalletWeight;
        PerPallet = sheet.PerPallet;
        Stackable = sheet.Stackable;
        UpdatedAt = sheet.UpdatedAt;
        UpdatedBy = sheet.UpdatedBy;
        Rotation = sheet.Rotation;
    }

    public ProductSheet ToSheet() => new(Code, Name, Unit, PalletLength, PalletWidth, PalletHeight, PalletWeight, PerPallet, UpdatedAt, UpdatedBy, Rotation, Stackable);

    internal sealed class Table : IEntityTypeConfiguration<ProductSheetRow>
    {
        public void Configure(EntityTypeBuilder<ProductSheetRow> sheet)
        {
            sheet.ToTable("product_sheets");
            sheet.HasKey(row => row.Code);
            sheet.Property(row => row.Code).HasMaxLength(ProductSheet.CodeMaxLength);
            sheet.Property(row => row.Name).HasMaxLength(ProductSheet.NameMaxLength);
            sheet.Property(row => row.Unit).HasMaxLength(ProductSheet.UnitMaxLength);
            sheet.Property(row => row.PalletWeight).HasPrecision(14, 3);
            sheet.Property(row => row.UpdatedBy).HasMaxLength(120);
            sheet.Property(row => row.Rotation).HasMaxLength(StockRotation.KeyMaxLength);
        }
    }
}
