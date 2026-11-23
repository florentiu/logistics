using System.Text.Json;
using Logistics.Domain.Settings;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Settings;

/// <summary>Setările firmei: documentul json din rândul „planning” al tabelei settings.</summary>
internal sealed class DbSettingsRepository(Database database) : ISettingsRepository
{
    /// <summary>Numele rândului: setările firmei (planificarea, transportatorii, depozitul).</summary>
    public const string Planning = "planning";

    public async Task<SettingsDocument?> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var value = await db.ValueAsync<string>("SELECT value FROM settings WHERE name = @name", new { name = Planning }).ConfigureAwait(false);

        return value is null ? null : JsonSerializer.Deserialize<SettingsDocument>(value, SettingsDocument.Json);
    }

    public async Task SaveAsync(SettingsDocument settings, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO settings (name, value) VALUES (@name, @value::json) ON CONFLICT (name) DO UPDATE SET value = EXCLUDED.value",
            new { name = Planning, value = DbJson.Text(JsonSerializer.SerializeToNode(settings, SettingsDocument.Json)!) }).ConfigureAwait(false);
    }

    public async Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync("DELETE FROM settings WHERE name = @name", new { name = Planning }).ConfigureAwait(false);
    }
}
