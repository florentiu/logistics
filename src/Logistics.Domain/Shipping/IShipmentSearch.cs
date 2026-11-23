namespace Logistics.Domain.Shipping;

/// <summary>
/// Ce se citește despre expedieri pentru oameni: lista paginii Expedieri, căutarea aplicației
/// (Ctrl K) și numărătorile din „De rezolvat”. Doar citește. Implementarea e în
/// <c>Infrastructure/</c> (<c>ShipmentSearch</c>, pe PostgreSQL).
/// </summary>
public interface IShipmentSearch
{
    /// <summary>Expedierile găsite, cele mai recente întâi: cel mult <paramref name="limit"/>, de la <paramref name="offset"/> (o pagină).</summary>
    Task<IReadOnlyList<ShipmentRecord>> FindAsync(ShipmentQuery query, int? limit = null, long offset = 0, CancellationToken cancellationToken = default);

    /// <summary>Câte expedieri sunt găsite, pe toate paginile.</summary>
    Task<int> CountAsync(ShipmentQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Câte cereri către transportator au rămas fără răspuns clar: s-au terminat fără răspuns sau
    /// s-au făcut înainte de <paramref name="askedBefore"/> (ca <see cref="CarrierRequest.IsUnanswered"/>).
    /// </summary>
    Task<int> UnansweredAsync(DateTimeOffset askedBefore, CancellationToken cancellationToken = default);

    /// <summary>Ultima problemă raportată la o expediere care e încă cu problemă: nota și comanda.</summary>
    Task<(string Note, string OrderNumber)?> LastIssueAsync(CancellationToken cancellationToken = default);

    /// <summary>Expedierile încă fără AWB din planurile de dinainte de <paramref name="day"/>: câte sunt și ziua celei mai vechi.</summary>
    Task<(int Count, DateOnly? Oldest)> ReadyBeforeAsync(DateOnly day, CancellationToken cancellationToken = default);
}

/// <summary>
/// Ce expedieri se caută. Fiecare condiție dată (nu null, nu goală) le restrânge; fără niciuna, toate.
/// </summary>
public sealed record ShipmentQuery
{
    /// <summary>Doar în stările astea.</summary>
    public IReadOnlyCollection<ShipmentStatus>? Statuses { get; init; }

    /// <summary>O parte din comandă, AWB sau client, fără să conteze literele mari.</summary>
    public string? Text { get; init; }

    /// <summary>Transportatorul (<c>Carrier.Id</c>).</summary>
    public string? Carrier { get; init; }

    /// <summary>Cu ultima schimbare înainte de momentul ăsta ...</summary>
    public DateTimeOffset? UpdatedBefore { get; init; }

    /// <summary>... sau de la momentul ăsta încoace.</summary>
    public DateTimeOffset? UpdatedSince { get; init; }
}
