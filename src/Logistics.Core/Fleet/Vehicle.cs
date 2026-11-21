using System.Text.Json.Nodes;

namespace Logistics.Fleet;

/// <summary>O mașină din flota proprie. Spațiul de încărcare e în cm.</summary>
public sealed record Vehicle(string Id, string Plate, string Type, int CargoL, int CargoW, int CargoH, string? Driver = null)
{
    public double CapacityM3 => (double)CargoL * CargoW * CargoH / 1e6;

    public JsonObject ToJson() => new()
    {
        ["id"] = Id,
        ["plate"] = Plate,
        ["type"] = Type,
        ["cargo"] = new JsonObject { ["l"] = CargoL, ["w"] = CargoW, ["h"] = CargoH },
        ["driver"] = Driver,
    };
}
