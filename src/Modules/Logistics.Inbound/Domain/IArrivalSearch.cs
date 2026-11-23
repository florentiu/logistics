namespace Logistics.Inbound.Domain;

/// <summary>
/// Sosirile pentru căutarea aplicației (Ctrl K). Doar citește. Implementarea e în
/// <c>Infrastructure/</c> (<c>ArrivalSearch</c>, pe PostgreSQL).
/// </summary>
public interface IArrivalSearch
{
    /// <summary>
    /// După numărul avizului, furnizor sau numărul auto (cu sau fără spații și cratime), fără să
    /// conteze literele mari. Avizul scris întreg vine primul, apoi cele mai noi; cel mult <paramref name="limit"/>.
    /// </summary>
    Task<IReadOnlyList<ArrivalSummary>> FindAsync(string text, int limit, CancellationToken cancellationToken = default);
}

/// <summary>O sosire găsită: avizul, furnizorul, numărul auto, când e așteptată și starea (<see cref="ArrivalStatus"/>, ca text).</summary>
public sealed record ArrivalSummary
{
    public required string Number { get; init; }

    public required string Supplier { get; init; }

    public string? Plate { get; init; }

    public DateTimeOffset ExpectedAt { get; init; }

    public required string Status { get; init; }
}
