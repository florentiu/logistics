namespace Logistics.Domain.Planning.Routing;

/// <summary>Distanța păstrată între două puncte (cheile lor, <see cref="Geo.Point.Key"/>).</summary>
public sealed record RoadDistance(string FromKey, string ToKey, double Km, double Minutes);
