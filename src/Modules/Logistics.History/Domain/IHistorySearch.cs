namespace Logistics.History.Domain;

/// <summary>
/// Istoricul pentru pagina Istoric: o zi, pe pagini. Doar citește. Implementarea e în
/// <c>Infrastructure/</c> (<c>DbHistoryRepository</c>, pe PostgreSQL).
/// </summary>
public interface IHistorySearch
{
    /// <summary>
    /// O pagină din ziua aleasă, cele mai noi întâi, și totalul filtrat, citite din aceeași stare
    /// a bazei. O pagină de după ultima dă ultima pagină.
    /// </summary>
    /// <param name="day">Ziua (ora României).</param>
    /// <param name="search">O parte din referință (comandă, colet, zi), fără să conteze literele mari; gol: toate.</param>
    /// <param name="action">Doar acțiunile de felul ăsta; null: toate.</param>
    /// <param name="page">Pagina, de la 1.</param>
    /// <param name="perPage">Câte acțiuni are o pagină.</param>
    /// <param name="cancellationToken">Oprește citirea.</param>
    Task<(IReadOnlyList<Entry> Entries, int Total)> ReadPageAsync(
        DateOnly day, string search, HistoryAction? action, int page, int perPage, CancellationToken cancellationToken = default);
}
