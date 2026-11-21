using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Web.Infrastructure;

namespace Logistics.Web.Modules;

/// <summary>
/// Ce module a ales firma: o listă JSON de id-uri în tabela settings, sub numele „modules”.
/// Fără rând, toate.
/// </summary>
public sealed class ModuleChoice(Database database)
{
    public const string Row = "modules";

    /// <summary>Id-urile alese, sau null pentru toate (și dacă documentul nu e o listă).</summary>
    public async Task<IReadOnlyList<string>?> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var value = await db.ValueAsync<string>("SELECT value FROM settings WHERE name = @name", new { name = Row }).ConfigureAwait(false);
        if (value is null)
        {
            return null;
        }
        return JsonNode.Parse(value) is JsonArray ids
            ? [.. ids.Where(id => id?.GetValueKind() == JsonValueKind.String).Select(id => id!.GetValue<string>())]
            : null;
    }

    /// <summary>Salvează alegerea; null înseamnă toate (rândul se șterge).</summary>
    public async Task SaveAsync(IReadOnlyList<string>? chosen, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        if (chosen is null)
        {
            await db.ExecuteAsync("DELETE FROM settings WHERE name = @name", new { name = Row }).ConfigureAwait(false);

            return;
        }
        await db.ExecuteAsync(
            "INSERT INTO settings (name, value) VALUES (@name, @value::json) ON CONFLICT (name) DO UPDATE SET value = EXCLUDED.value",
            new { name = Row, value = new JsonArray([.. chosen.Select(id => (JsonNode?)id)]).ToJsonString() }).ConfigureAwait(false);
    }
}
