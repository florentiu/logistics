using Logistics.Domain.Warehouse.Rotation;

namespace Logistics.Domain.Warehouse;

/// <summary>
/// O mișcare de stoc, așa cum rămâne în registru: când, ce, cât, de unde (null = din afara
/// depozitului), unde (null = iese din depozit), pentru ce (avizul, comanda), cine și lotul
/// (<see cref="Batch"/>, <see cref="Expires"/>; gol: fără lot).
/// </summary>
/// <remarks>
/// O mișcare cu lot ia doar din lotul acela; una fără lot ia din loturi după regula de rotație a
/// produsului (<see cref="Rotation"/>; fără ea, FEFO), iar în registru rămâne câte un rând pe lotul
/// din care a luat. Cu <see cref="FreshOn"/>, doar marfă neexpirată la data aceea (culegerea).
/// </remarks>
public sealed record StockMove(
    DateTimeOffset At,
    MoveKind Kind,
    string ProductCode,
    string ProductName,
    string Unit,
    decimal Quantity,
    string? From,
    string? To,
    string Reference,
    string UserName,
    string Batch = "",
    DateOnly? Expires = null)
{
    /// <summary>Ia doar marfă care nu e expirată la data asta (null: oricare).</summary>
    public DateOnly? FreshOn { get; init; }

    /// <summary>În ce ordine pleacă loturile din locație (null: <see cref="StockRotation.Default"/>). Nu rămâne în registru.</summary>
    public RotationRule? Rotation { get; init; }

    /// <summary>Loturile din locație în ordinea în care pleacă, după <see cref="Rotation"/>.</summary>
    public IEnumerable<T> InOrder<T>(IEnumerable<T> lots, Func<T, LotFacts> facts) => (Rotation ?? StockRotation.Default).OrderLots(lots, facts);

    /// <summary>Mișcarea e a unui lot anume (are număr de lot sau dată de expirare)?</summary>
    public bool HasLot => Batch.Length > 0 || Expires is not null;
}
