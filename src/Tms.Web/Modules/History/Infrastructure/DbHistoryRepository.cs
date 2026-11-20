using System.Text.Json;
using Tms.History;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.History.Infrastructure;

/// <summary>Istoricul acțiunilor, în tabela history (detaliile ca JSON).</summary>
public sealed class DbHistoryRepository(Database database) : IHistoryRepository
{
    public async Task AddAsync(Entry entry, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            INSERT INTO history (at, user_id, user_name, action, subject, details)
            VALUES (@at, @userId, @userName, @action, @subject, @details)
            """,
            new
            {
                at = DbValues.Local(entry.At),
                userId = (long?)entry.Actor.Id,
                userName = entry.Actor.Name,
                action = entry.Action.Value,
                subject = entry.Subject,
                details = DbValues.Json(entry.Details),
            }).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Entry>> BetweenAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var text = Texts.Trim(search ?? "");
        var matching = text.Length > 0 ? " AND LOWER(subject) LIKE @pattern ESCAPE '!'" : "";
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            $"SELECT * FROM history WHERE at >= @from AND at < @to{matching} ORDER BY at DESC, id DESC",
            new { from = DbValues.Local(from), to = DbValues.Local(to), pattern = $"%{Literal(text.ToLowerInvariant())}%" }).ConfigureAwait(false);

        List<Entry> entries = [];
        foreach (var row in rows)
        {
            // o acțiune care nu mai există (date vechi) sau detalii stricate: lăsate deoparte
            if (HistoryAction.TryFrom(row.GetString("action")) is { } action
                && row.GetJsonOrNull("details") is { ValueKind: JsonValueKind.Object or JsonValueKind.Array } details)
            {
                entries.Add(new Entry(
                    row.GetTime("at"),
                    new Actor(row.GetInt32OrNull("user_id"), row.GetString("user_name")),
                    action,
                    row.GetString("subject"),
                    details));
            }
        }

        return entries;
    }

    // textul căutat, literă cu literă: %, _ și ! nu sunt caractere speciale
    private static string Literal(string text) =>
        text.Replace("!", "!!", StringComparison.Ordinal).Replace("%", "!%", StringComparison.Ordinal).Replace("_", "!_", StringComparison.Ordinal);
}
