using Logistics.Domain.Warehouse.Counts;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>
/// Un inventar (tabela stock_counts), cu rafturile lui (<see cref="Locations"/>, tabela
/// stock_count_locations) și produsele fiecărui raft (tabela stock_count_lines).
/// </summary>
internal sealed class StockCountRow
{
    public int Id { get; set; }

    public required string Status { get; set; }

    public bool Blind { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public required string StartedBy { get; set; }

    public DateTimeOffset? ClosedAt { get; set; }

    public string? ClosedBy { get; set; }

    public List<StockCountLocationRow> Locations { get; set; } = [];

    public static StockCountRow From(StockCount count) => new()
    {
        Status = count.Status.Value,
        Blind = count.Blind,
        StartedAt = count.StartedAt,
        StartedBy = count.StartedBy,
        ClosedAt = count.ClosedAt,
        ClosedBy = count.ClosedBy,
        Locations = [.. count.Locations.Select((location, index) => StockCountLocationRow.From(location, index))],
    };

    /// <summary>Inventarul din domeniu; null pentru o stare pe care aplicația n-o cunoaște.</summary>
    public StockCount? ToCount() =>
        CountStatus.TryFrom(Status) is { } status
            ? new StockCount(Id, status, Blind, StartedAt, StartedBy, [.. Locations.OrderBy(l => l.Position).Select(l => l.ToLocation())], ClosedAt, ClosedBy)
            : null;

    internal sealed class Table : IEntityTypeConfiguration<StockCountRow>
    {
        public void Configure(EntityTypeBuilder<StockCountRow> count)
        {
            count.ToTable("stock_counts");
            count.Property(row => row.Status).HasMaxLength(20);
            count.Property(row => row.StartedBy).HasMaxLength(200);
            count.Property(row => row.ClosedBy).HasMaxLength(200);
            count.HasMany(row => row.Locations).WithOne().HasForeignKey(location => location.CountId).OnDelete(DeleteBehavior.Cascade);
            count.HasIndex(row => row.Status);
        }
    }
}

/// <summary>Un raft dintr-un inventar (tabela stock_count_locations): blocarea de dinainte, cine și când l-a numărat.</summary>
internal sealed class StockCountLocationRow
{
    public long Id { get; set; }

    public int CountId { get; set; }

    /// <summary>Locul în inventar (ordinea drumului de culegere).</summary>
    public int Position { get; set; }

    public required string Location { get; set; }

    public string? PreviousBlock { get; set; }

    public DateTimeOffset? CountedAt { get; set; }

    public string? CountedBy { get; set; }

    public List<StockCountLineRow> Lines { get; set; } = [];

    public static StockCountLocationRow From(CountLocation location, int position) => new()
    {
        Position = position,
        Location = location.Code,
        PreviousBlock = location.PreviousBlock,
        CountedAt = location.CountedAt,
        CountedBy = location.CountedBy,
        Lines = [.. location.Lines.Select((line, index) => StockCountLineRow.From(line, index))],
    };

    public CountLocation ToLocation() =>
        new(Location, PreviousBlock, [.. Lines.OrderBy(l => l.Position).Select(l => new CountLine(l.ProductCode, l.ProductName, l.Unit, l.Expected, l.Counted))], CountedAt, CountedBy);

    internal sealed class Table : IEntityTypeConfiguration<StockCountLocationRow>
    {
        public void Configure(EntityTypeBuilder<StockCountLocationRow> location)
        {
            location.ToTable("stock_count_locations");
            location.Property(row => row.Location).HasMaxLength(20);
            location.Property(row => row.PreviousBlock).HasMaxLength(Domain.Warehouse.Location.ReasonMaxLength);
            location.Property(row => row.CountedBy).HasMaxLength(200);
            location.HasMany(row => row.Lines).WithOne().HasForeignKey(line => line.CountLocationId).OnDelete(DeleteBehavior.Cascade);
            location.HasIndex(row => new { row.CountId, row.Location }).IsUnique();
        }
    }
}

/// <summary>Un produs dintr-un raft numărat (tabela stock_count_lines): cât era la pornire și cât s-a găsit.</summary>
internal sealed class StockCountLineRow
{
    public long Id { get; set; }

    public long CountLocationId { get; set; }

    public int Position { get; set; }

    public required string ProductCode { get; set; }

    public required string ProductName { get; set; }

    public required string Unit { get; set; }

    public decimal Expected { get; set; }

    public decimal? Counted { get; set; }

    public static StockCountLineRow From(CountLine line, int position) => new()
    {
        Position = position,
        ProductCode = line.ProductCode,
        ProductName = line.ProductName,
        Unit = line.Unit,
        Expected = line.Expected,
        Counted = line.Counted,
    };

    internal sealed class Table : IEntityTypeConfiguration<StockCountLineRow>
    {
        public void Configure(EntityTypeBuilder<StockCountLineRow> line)
        {
            line.ToTable("stock_count_lines");
            line.Property(row => row.ProductCode).HasMaxLength(40);
            line.Property(row => row.ProductName).HasMaxLength(120);
            line.Property(row => row.Unit).HasMaxLength(10);
            line.Property(row => row.Expected).HasPrecision(14, 3);
            line.Property(row => row.Counted).HasPrecision(14, 3);
        }
    }
}
