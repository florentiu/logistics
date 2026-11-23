namespace Logistics.Domain.Shipping;

/// <summary>
/// Lista expedierilor, pentru pagina Expedieri și căutarea aplicației (Ctrl K). Doar citește.
/// Implementarea e în infrastructură (<c>ShipmentSearch</c>, pe PostgreSQL).
/// </summary>
public interface IShipmentSearch
{
    /// <summary>Expedierile găsite, cele mai recente întâi: cel mult <paramref name="limit"/>, de la <paramref name="offset"/> (o pagină).</summary>
    Task<IReadOnlyList<ShipmentRecord>> FindAsync(ShipmentQuery query, int? limit = null, long offset = 0, CancellationToken cancellationToken = default);

    /// <summary>Câte expedieri sunt găsite, pe toate paginile.</summary>
    Task<int> CountAsync(ShipmentQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// Ce expedieri se caută. Fiecare condiție dată (nu null, nu goală) le restrânge; fără niciuna, toate.
/// </summary>
public sealed record ShipmentQuery
{
    public ShipmentStatus? Status { get; init; }

    /// <summary>O parte din comandă, AWB sau client, fără să conteze literele mari.</summary>
    public string? Text { get; init; }

    /// <summary>Transportatorul (<c>Carrier.Id</c>).</summary>
    public string? Carrier { get; init; }
}
