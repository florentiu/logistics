using System.Globalization;
using System.Text.Json.Nodes;

namespace Logistics.Kernel.Geo;

/// <summary>Un punct pe hartă.</summary>
public sealed record Point(double Lat, double Lng)
{
    /// <summary>Cheia punctului: „lat,lng” cu 5 zecimale (~1 m).</summary>
    public string Key => string.Create(CultureInfo.InvariantCulture, $"{Lat:F5},{Lng:F5}");

    public JsonObject ToJson() => new() { ["lat"] = Lat, ["lng"] = Lng };
}
