using Logistics.Domain.History;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.History;

/// <summary>Istoricul acțiunilor, în tabela history (detaliile ca document json).</summary>
internal sealed class DbHistoryRepository(LogisticsDbContext context) : IHistoryRepository, IHistorySearch
{
    private static readonly string[] KnownActions = [.. Enum.GetValues<HistoryAction>().Select(action => action.Value)];

    public async Task AddAsync(Entry entry, CancellationToken cancellationToken = default)
    {
        context.History.Add(HistoryRow.From(entry));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Entry>> BetweenAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var text = (search ?? "").Trim();
        var rows = await Matching(context.History.Where(row => row.At >= from && row.At < to), text)
            .OrderByDescending(row => row.At)
            .ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return ReadEntries(rows);
    }

    public async Task<(IReadOnlyList<Entry> Entries, int Total)> ReadPageAsync(
        DateOnly day, string search, HistoryAction? action, int page, int perPage, CancellationToken cancellationToken = default)
    {
        var (from, to) = RomanianClock.Day(day);
        var actions = action is { } chosen ? [chosen.Value] : KnownActions;

        // doar ce se poate arăta: o acțiune cunoscută, cu detaliile un obiect sau o listă json
        var matching = Matching(
            context.History
                .Where(row => row.At >= from && row.At < to && actions.Contains(row.Action))
                .Where(TextSearch.StartsWithAny<HistoryRow>(row => row.Details, "{", "[")),
            search);
        var total = await matching.CountAsync(cancellationToken).ConfigureAwait(false);
        // o pagină de după ultima arată ultima pagină
        var shown = Math.Clamp(page - 1, 0, Math.Max(total - 1, 0) / perPage);
        var rows = await matching
            .OrderByDescending(row => row.At)
            .ThenByDescending(row => row.Id)
            .Skip(shown * perPage)
            .Take(perPage)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return (ReadEntries(rows), total);
    }

    /// <summary>Rândurile al căror subiect conține textul, fără să conteze literele mari; un text gol nu filtrează.</summary>
    private static IQueryable<HistoryRow> Matching(IQueryable<HistoryRow> rows, string search) =>
        search.Length == 0 ? rows : rows.Where(TextSearch.AnyContains<HistoryRow>(search, row => row.Subject));

    // ce aplicația nu mai poate arăta (o acțiune scoasă, detalii în altă formă) se lasă deoparte
    private static List<Entry> ReadEntries(IReadOnlyList<HistoryRow> rows) => [.. rows.Select(row => row.ToEntry()).OfType<Entry>()];
}
