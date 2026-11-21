using System.Text.Json.Nodes;
using Tms.Labels;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Labels.Infrastructure;

/// <summary>Corecturile foilor, în tabela label_overrides (câmpurile ca document json).</summary>
public sealed class DbLabelOverrideRepository(Database database) : ILabelOverrideRepository
{
    public async Task<IReadOnlyDictionary<string, CorrectedFields>> FindAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<(string Key, string Fields)>(
            "SELECT key, fields FROM label_overrides WHERE key = ANY(@keys) ORDER BY key",
            new { keys = keys.ToArray() }).ConfigureAwait(false);

        var found = new OrderedDictionary<string, CorrectedFields>();
        foreach (var (key, fields) in rows)
        {
            // câmpurile care nu mai există se lasă deoparte (CorrectedFields.Of)
            found[key] = JsonNode.Parse(fields) is JsonObject values ? CorrectedFields.Of(values) : CorrectedFields.None;
        }

        return found;
    }

    public async Task InsertAsync(string key, CorrectedFields fields, DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO label_overrides (key, fields, updated_at) VALUES (@key, @fields::json, @at)",
            new { key, fields = DbJson.Text(fields.ToJson()), at }).ConfigureAwait(false);
    }

    public async Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync("DELETE FROM label_overrides WHERE key = ANY(@keys)", new { keys = keys.ToArray() }).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<string>> KeysAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.QueryAsync<string>("SELECT key FROM label_overrides ORDER BY key").ConfigureAwait(false);
    }
}
