using System.Text.Json;
using System.Text.Json.Nodes;
using Tms.Settings;

namespace Tms.Web.Infrastructure;

/// <summary>Setările firmei, ca JSON în rândul „planning” din tabela settings.</summary>
public sealed class DbSettingsRepository(Database database) : ISettingsRepository
{
    /// <summary>Numele rândului: setările firmei (planificarea, transportatorii, depozitul).</summary>
    public const string Planning = "planning";

    public async Task<JsonObject> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var value = await db.ValueAsync<string>("SELECT value FROM settings WHERE name = @name", new { name = Planning }).ConfigureAwait(false);

        return value is not null && Parse(value) is JsonObject settings ? settings : [];
    }

    public async Task SaveAsync(JsonObject settings, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO settings (name, value) VALUES (@name, @value) ON CONFLICT (name) DO UPDATE SET value = EXCLUDED.value",
            new { name = Planning, value = settings.ToJsonString() }).ConfigureAwait(false);
    }

    public async Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync("DELETE FROM settings WHERE name = @name", new { name = Planning }).ConfigureAwait(false);
    }

    // un rând stricat (nu e JSON) e ca niciunul: rămân setările implicite
    private static JsonNode? Parse(string value)
    {
        try
        {
            return JsonNode.Parse(value);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
