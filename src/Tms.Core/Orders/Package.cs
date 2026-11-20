using System.Text.Json;
using System.Text.Json.Nodes;
using Tms.Shared;

namespace Tms.Orders;

/// <summary>O cutie sau un palet din comandă: dimensiunile în cm, greutatea în kg.</summary>
public sealed record Package(int L, int W, int H, double Kg)
{
    public static Package FromArray(JsonElement package) => new(
        package.Field("l").ReadInt32(),
        package.Field("w").ReadInt32(),
        package.Field("h").ReadInt32(),
        package.Field("kg").ReadDouble());

    public long VolumeCm3 => (long)L * W * H;

    /// <summary>Europalet (120 × 80) sau mai mare.</summary>
    public bool IsPallet => L >= 120 && W >= 80;

    public JsonObject ToJson() => new() { ["l"] = L, ["w"] = W, ["h"] = H, ["kg"] = Kg };
}
