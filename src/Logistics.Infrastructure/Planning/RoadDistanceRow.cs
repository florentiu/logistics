using Logistics.Domain.Planning.Routing;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Planning;

/// <summary>Distanța pe drum între două puncte, aflată de la serverul de rutare (tabela road_distances).</summary>
internal sealed class RoadDistanceRow
{
    public required string FromKey { get; set; }

    public required string ToKey { get; set; }

    public double Km { get; set; }

    public double Minutes { get; set; }

    public static RoadDistanceRow From(RoadDistance distance) =>
        new() { FromKey = distance.FromKey, ToKey = distance.ToKey, Km = distance.Km, Minutes = distance.Minutes };

    public RoadDistance ToDistance() => new(FromKey, ToKey, Km, Minutes);

    internal sealed class Table : IEntityTypeConfiguration<RoadDistanceRow>
    {
        public void Configure(EntityTypeBuilder<RoadDistanceRow> distance)
        {
            distance.ToTable("road_distances");
            distance.HasKey(row => new { row.FromKey, row.ToKey });
            distance.Property(row => row.FromKey).HasMaxLength(24);
            distance.Property(row => row.ToKey).HasMaxLength(24);
        }
    }
}
