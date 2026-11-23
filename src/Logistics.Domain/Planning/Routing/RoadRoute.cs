using System.Text.Json.Nodes;
using Logistics.Domain.Geo;

namespace Logistics.Domain.Planning.Routing;

/// <summary>Drumul real al unei curse: punctele lui (simplificate), lungimea și durata.</summary>
public sealed record RoadRoute(IReadOnlyList<Point> Coords, double Km, double Minutes)
{
    /// <summary>Punctele ca [lat, lng], cum le desenează harta.</summary>
    public JsonObject ToJson() => new()
    {
        ["coords"] = new JsonArray([.. Coords.Select(p => (JsonNode?)new JsonArray(p.Lat, p.Lng))]),
        ["km"] = Km,
        ["minutes"] = Minutes,
    };
}
