using System.Text.Json.Nodes;
using Tms.Shared;

namespace Tms.Fleet;

/// <summary>O mașină din flota proprie. Spațiul de încărcare e în cm.</summary>
public sealed record Vehicle(string Id, string Plate, string Type, int CargoL, int CargoW, int CargoH, string? Driver = null)
{
    /// <summary>Din rândul tabelei de mașini (cargo_l, cargo_w, cargo_h în cm).</summary>
    public static Vehicle FromRow(Row row) => new(
        Id: row.GetString("id"),
        Plate: row.GetString("plate"),
        Type: row.GetString("type"),
        CargoL: row.GetInt32("cargo_l"),
        CargoW: row.GetInt32("cargo_w"),
        CargoH: row.GetInt32("cargo_h"),
        Driver: row.GetStringOrNull("driver"));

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
