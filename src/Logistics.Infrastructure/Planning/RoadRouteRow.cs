using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.Geo;
using Logistics.Domain.Planning.Routing;
using Logistics.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Planning;

/// <summary>Un drum desenat, aflat de la serverul de rutare (tabela road_routes): geometria ca text json, <c>[[lat, lng], ...]</c>.</summary>
internal sealed class RoadRouteRow
{
    public required string RouteKey { get; set; }

    public double Km { get; set; }

    public double Minutes { get; set; }

    public required string Geometry { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public static RoadRouteRow From(string hash, RoadRoute route, DateTimeOffset createdAt) => new()
    {
        RouteKey = hash,
        Km = route.Km,
        Minutes = route.Minutes,
        Geometry = new JsonArray([.. route.Coords.Select(p => (JsonNode?)new JsonArray(p.Lat, p.Lng))]).ToJsonString(),
        CreatedAt = createdAt,
    };

    public RoadRoute ToRoute() =>
        new(
            DbJson.Parse(Geometry) is { ValueKind: JsonValueKind.Array } points
                ? [.. points.EnumerateArray().Select(p => new Point(p[0].GetDouble(), p[1].GetDouble()))]
                : [],
            Km,
            Minutes);

    internal sealed class Table : IEntityTypeConfiguration<RoadRouteRow>
    {
        public void Configure(EntityTypeBuilder<RoadRouteRow> route)
        {
            route.ToTable("road_routes");
            route.HasKey(row => row.RouteKey);
            route.Property(row => row.RouteKey).HasMaxLength(64);
        }
    }
}
