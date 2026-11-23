using System.Text.Json;
using Logistics.Domain.Planning.Dashboard;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Planning;

/// <summary>Aranjarea panoului principal (<see cref="IDashboardLayoutStore"/>): documentul json din rândul „dashboard” al tabelei settings.</summary>
internal sealed class DbDashboardLayoutStore(Database database) : IDashboardLayoutStore
{
    public const string Row = "dashboard";

    public async Task<DashboardLayout?> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var value = await db.ValueAsync<string>("SELECT value FROM settings WHERE name = @name", new { name = Row }).ConfigureAwait(false);
        if (value is null)
        {
            return null;
        }

        try
        {
            return DocumentJson.Read<DashboardLayout>(value);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task SaveAsync(DashboardLayout layout, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO settings (name, value) VALUES (@name, @value::json) ON CONFLICT (name) DO UPDATE SET value = EXCLUDED.value",
            new { name = Row, value = JsonSerializer.Serialize(layout, DocumentJson.Options) }).ConfigureAwait(false);
    }
}
