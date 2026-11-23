namespace Logistics.Domain.Warehouse;

/// <summary>
/// O mișcare de stoc, așa cum rămâne în registru: când, ce, cât, de unde (null = din afara
/// depozitului), unde (null = iese din depozit), pentru ce (avizul, comanda) și cine.
/// </summary>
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
    string UserName);
