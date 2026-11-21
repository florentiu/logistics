using System.Text.Json;
using Tms.History;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.History.Infrastructure;

/// <summary>Istoricul acțiunilor, în tabela history (detaliile ca document json).</summary>
public sealed class DbHistoryRepository(Database database) : IHistoryRepository
{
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

        List<Entry> entries = [];
        foreach (var row in rows)
        {
            // o acțiune pe care aplicația n-o mai cunoaște: lăsată deoparte
            if (HistoryAction.TryFrom(row.Action) is { } action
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

        public required string Action { get; init; }

        public required string Subject { get; init; }

        public required string Details { get; init; }
    }
}
