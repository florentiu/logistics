using System.Text.Json;
using Logistics.History.Domain;
using Logistics.Kernel;
using Logistics.Platform.Data;
using Logistics.Platform.Modules;

namespace Logistics.History.Infrastructure;

/// <summary>Istoricul acțiunilor, în tabela history (detaliile ca document json).</summary>
public sealed class DbHistoryRepository(Database database) : IHistoryRepository
{
    private static readonly string[] KnownActions = Enum.GetValues<HistoryAction>().Select(action => action.Value).ToArray();

    public async Task AddAsync(Entry entry, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            INSERT INTO history (at, user_id, user_name, action, subject, details)
            VALUES (@at, @userId, @userName, @action, @subject, @details::json)
            """,
            new
            {
                at = entry.At,
                userId = (long?)entry.Actor.Id,
                userName = entry.Actor.Name,
                action = entry.Action.Value,
                subject = entry.Subject,
                details = DbJson.Text(entry.Details),
            }).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Entry>> BetweenAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var text = (search ?? "").Trim();
        var matching = text.Length > 0 ? " AND subject ILIKE @pattern" : "";
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<EntryRow>(
            $"SELECT * FROM history WHERE at >= @from AND at < @to{matching} ORDER BY at DESC, id DESC",
            new { from, to, pattern = SqlText.Contains(text) }).ConfigureAwait(false);

        return ReadEntries(rows);
    }

    /// <summary>O pagină din ziua aleasă și totalul filtrat, citite din aceeași stare a bazei.</summary>
    public async Task<(IReadOnlyList<Entry> Entries, int Total)> ReadPageAsync(
        DateOnly day, string search, HistoryAction? action, int page, int perPage, CancellationToken cancellationToken)
    {
        var (from, to) = RomanianClock.Day(day);
        var matching = search.Length > 0 ? " AND subject ILIKE @pattern" : "";
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<EntryRow>(
            $"""
            WITH matching AS NOT MATERIALIZED (
                SELECT id, at, user_id, user_name, action, subject, details FROM history
                WHERE at >= @from AND at < @to AND action = ANY(@actions){matching}
                    AND json_typeof(details) IN ('object', 'array')
            ), total AS (SELECT count(*)::int AS count FROM matching)
            SELECT recent.*, total.count AS total
            FROM total
            LEFT JOIN LATERAL (
                SELECT * FROM matching ORDER BY at DESC, id DESC
                LIMIT @perPage OFFSET LEAST(@page - 1, GREATEST(total.count - 1, 0) / @perPage) * @perPage
            ) AS recent ON TRUE
            ORDER BY recent.at DESC, recent.id DESC
            """,
            new
            {
                from,
                to,
                actions = action is { } chosen ? [chosen.Value] : KnownActions,
                pattern = SqlText.Contains(search),
                page,
                perPage,
            }).ConfigureAwait(false);

        return (ReadEntries(rows), rows[0].Total);
    }

    private static List<Entry> ReadEntries(IReadOnlyList<EntryRow> rows)
    {
        List<Entry> entries = [];
        foreach (var row in rows)
        {
            // Rândul fără acțiune păstrează totalul unei pagini goale.
            if (row.Action is { } value && HistoryAction.TryFrom(value) is { } action
                && DbJson.Parse(row.Details) is { ValueKind: JsonValueKind.Object or JsonValueKind.Array } details)
            {
                entries.Add(new Entry(row.At, new Actor(row.UserId is { } id ? checked((int)id) : null, row.UserName), action, row.Subject, details));
            }
        }

        return entries;
    }

    /// <summary>Un rând din history.</summary>
    private sealed record EntryRow
    {
        public DateTimeOffset At { get; init; }

        public long? UserId { get; init; }

        public required string UserName { get; init; }

        public string? Action { get; init; }

        public required string Subject { get; init; }

        public required string Details { get; init; }

        public int Total { get; init; }
    }
}
