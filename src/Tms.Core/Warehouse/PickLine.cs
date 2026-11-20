using Tms.Shared;

namespace Tms.Warehouse;

/// <summary>
/// Un rând al listei de culegere: cât dintr-un produs se ia de pe un raft. Fără raft
/// (Location null) e cantitatea care nu are stoc: lipsește. După culegere, cât s-a luat.
/// </summary>
public sealed record PickLine(string Sku, string Name, string Unit, double Quantity, string? Location, double? Picked = null)
{
    /// <summary>Lipsește din stoc (nu are de unde să fie culeasă)?</summary>
    public bool IsMissing => Location is null;

    /// <summary>Același rând, cu încă atât de luat (de pe același raft sau tot lipsă).</summary>
    public PickLine Plus(double quantity) => this with { Quantity = Rounding.Round(Quantity + quantity, 3) };

    public PickLine WithPicked(double picked) => this with { Picked = picked };
}
