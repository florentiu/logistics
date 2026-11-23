using System.Text.Json.Nodes;
using Logistics.Kernel.Geo;

namespace Logistics.Settings.Domain;

/// <summary>Depozitul: locul de unde pleacă și unde se întorc mașinile.</summary>
public sealed record Depot(string Name, string County, string Zone, Point Point)
{
    /// <summary>Depozitul implicit (până îl alegi în Setări).</summary>
    public const string DefaultCity = "București";

    /// <summary>Localitatea depozitului din Setări sau, dacă nu o găsim, cea implicită.</summary>
    public static Depot Locate(string? name)
    {
        var city = Locations.City(name ?? "") ?? Locations.City(DefaultCity)!;

        return new Depot(city.Name, city.County, city.Zone, city.Point);
    }

    public JsonObject ToJson() => new()
    {
        ["name"] = Name,
        ["county"] = County,
        ["zone"] = Zone,
        ["lat"] = Point.Lat,
        ["lng"] = Point.Lng,
    };
}
