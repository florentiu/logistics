using System.Text.Json.Nodes;

namespace Logistics.Orders.Domain;

/// <summary>O cutie sau un palet din comandă: dimensiunile în cm, greutatea în kg (în documente: l, w, h, kg).</summary>
public sealed record Package(int L, int W, int H, double Kg)
{
    public long VolumeCm3 => (long)L * W * H;

    /// <summary>Europalet (120 × 80) sau mai mare.</summary>
    public bool IsPallet => L >= 120 && W >= 80;

    public JsonObject ToJson() => new() { ["l"] = L, ["w"] = W, ["h"] = H, ["kg"] = Kg };
}
