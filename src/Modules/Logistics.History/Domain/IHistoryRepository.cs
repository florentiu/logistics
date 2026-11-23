namespace Logistics.History.Domain;

/// <summary>Istoricul acțiunilor. Implementările păstrează numele utilizatorului de atunci.</summary>
public interface IHistoryRepository
{
    Task AddAsync(Entry entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// Acțiunile din [from, to), cele mai noi întâi; o acțiune care nu se mai poate citi (de
    /// exemplu una scoasă din aplicație) se lasă deoparte.
    /// </summary>
    /// <param name="from">De la (inclusiv).</param>
    /// <param name="to">Până la (exclusiv).</param>
    /// <param name="search">O parte din comandă, colet sau zi (fără să conteze literele mari).</param>
    /// <param name="cancellationToken">Oprește citirea.</param>
    Task<IReadOnlyList<Entry>> BetweenAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? search = null,
        CancellationToken cancellationToken = default);
}
