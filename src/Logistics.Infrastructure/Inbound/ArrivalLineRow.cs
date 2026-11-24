using System.Text.Json;
using Logistics.Domain.Inbound;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Inbound;

/// <summary>Un produs al unei sosiri (tabela arrival_lines): cât e așteptat, cât a venit, cât e deteriorat și loturile.</summary>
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

    /// <summary>Loturile marfii bune, ca JSON (<c>[{ number, expires, quantity }]</c>); null: fără lot.</summary>
    public string? Batches { get; set; }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string? Write(IReadOnlyList<LineBatch> batches) => batches.Count == 0 ? null : JsonSerializer.Serialize(batches, Json);

    public IReadOnlyList<LineBatch>? Read() => Batches is { Length: > 0 } json ? JsonSerializer.Deserialize<List<LineBatch>>(json, Json) : null;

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
