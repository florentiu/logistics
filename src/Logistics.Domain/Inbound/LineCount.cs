namespace Logistics.Domain.Inbound;

/// <summary>
/// Ce s-a numărat la recepție pentru un produs: cât a venit, cât din asta e deteriorat și, dacă
/// marfa are lot sau dată de expirare, loturile marfii bune (<see cref="LineBatch"/>).
/// </summary>
public readonly record struct LineCount(decimal Received, decimal Damaged, IReadOnlyList<LineBatch>? Batches = null);
