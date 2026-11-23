namespace Logistics.Planning.Domain.Routing;

/// <summary>Distanța păstrată între două puncte (cheile lor, <see cref="Kernel.Geo.Point.Key"/>).</summary>
public sealed record RoadDistance(string FromKey, string ToKey, double Km, double Minutes);
