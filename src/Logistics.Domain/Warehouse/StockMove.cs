namespace Logistics.Domain.Warehouse;

/// <summary>
/// O mișcare de stoc, așa cum rămâne în registru: când, ce, cât, de unde (null = din afara
/// depozitului), unde (null = iese din depozit), pentru ce (avizul, comanda), cine și lotul
/// (<see cref="Batch"/>, <see cref="Expires"/>; gol: fără lot).
/// </summary>
/// <remarks>
/// O mișcare cu lot ia doar din lotul acela; una fără lot ia din loturi după FEFO (<see cref="Lots"/>),
/// iar în registru rămâne câte un rând pe lotul din care a luat. Cu <see cref="FreshOn"/>, doar marfă
/// neexpirată la data aceea (culegerea).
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

    /// <summary>Mișcarea e a unui lot anume (are număr de lot sau dată de expirare)?</summary>
    public bool HasLot => Batch.Length > 0 || Expires is not null;
}
