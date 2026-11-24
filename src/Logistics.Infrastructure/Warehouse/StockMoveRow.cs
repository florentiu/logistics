using Logistics.Domain.Warehouse;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>O mișcare din registrul depozitului (tabela stock_moves): de unde, unde, cât și de ce (<see cref="Reference"/>).</summary>
internal sealed class StockMoveRow
{
    public long Id { get; set; }

    public DateTimeOffset At { get; set; }

    public required string Kind { get; set; }

    public required string ProductCode { get; set; }

    public required string ProductName { get; set; }

    public required string Unit { get; set; }

    public decimal Quantity { get; set; }

    public string? FromLocation { get; set; }

    public string? ToLocation { get; set; }

    public string Reference { get; set; } = "";

    public required string UserName { get; set; }

    /// <summary>Lotul mutat (gol: fără lot) și data lui de expirare.</summary>
    public string Batch { get; set; } = "";

    public DateOnly? Expires { get; set; }

    public static StockMoveRow From(StockMove move) => new()
    {
        At = move.At,
        Kind = move.Kind.Value,
        ProductCode = move.ProductCode,
        ProductName = move.ProductName,
        Unit = move.Unit,
        Quantity = move.Quantity,
        FromLocation = move.From,
        ToLocation = move.To,
        Reference = move.Reference,
        UserName = move.UserName,
        Batch = move.Batch,
        Expires = move.Expires,
    };

    /// <summary>Mișcarea din domeniu; null pentru un fel de mișcare pe care aplicația n-o cunoaște.</summary>
    public StockMove? ToMove() =>
        MoveKind.TryFrom(Kind) is { } kind
            ? new StockMove(At, kind, ProductCode, ProductName, Unit, Quantity, FromLocation, ToLocation, Reference, UserName, Batch, Expires)
            : null;

    internal sealed class Table : IEntityTypeConfiguration<StockMoveRow>
    {
        public void Configure(EntityTypeBuilder<StockMoveRow> move)
        {
            move.ToTable("stock_moves");
            move.Property(row => row.Kind).HasMaxLength(20);
            move.Property(row => row.ProductCode).HasMaxLength(40);
            move.Property(row => row.ProductName).HasMaxLength(120);
            move.Property(row => row.Unit).HasMaxLength(10);
            move.Property(row => row.Quantity).HasPrecision(14, 3);
            move.Property(row => row.FromLocation).HasMaxLength(20);
            move.Property(row => row.ToLocation).HasMaxLength(20);
            move.Property(row => row.Reference).HasMaxLength(40);
            move.Property(row => row.Batch).HasMaxLength(40);
            move.HasIndex(row => row.At);
            move.HasIndex(row => row.ProductCode);
            move.HasIndex(row => new { row.Reference, row.ProductCode });
        }
    }
}
