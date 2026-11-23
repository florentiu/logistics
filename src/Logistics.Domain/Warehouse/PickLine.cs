namespace Logistics.Domain.Warehouse;

/// <summary>
/// Un rând al listei de culegere: cât dintr-un produs se ia de pe un raft. Fără raft
/// (Location null) e cantitatea care nu are stoc: lipsește. După culegere, cât s-a luat.
/// </summary>
public sealed record PickLine(string Sku, string Name, string Unit, decimal Quantity, string? Location, decimal? Picked = null)
{
    /// <summary>Lipsește din stoc (nu are de unde să fie culeasă)?</summary>
    public bool IsMissing => Location is null;

    /// <summary>Același rând, cu încă atât de luat (de pe același raft sau tot lipsă).</summary>
    public PickLine Plus(decimal quantity) => this with { Quantity = Quantity + quantity };

    public PickLine WithPicked(decimal picked) => this with { Picked = picked };
}
