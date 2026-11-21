using System.Text.Json;
using Logistics.Shared;
using Logistics.Web.Infrastructure;

namespace Logistics.Web.Modules.Planning.Dashboard;

/// <summary>
/// Aranjarea salvată a panoului principal: documentul json din rândul „dashboard” al tabelei
/// settings. Fără rând, sau cu un document care nu mai e valid, aranjarea implicită.
/// </summary>
public sealed class DashboardLayouts(Database database, DashboardLayoutValidator validator)
{
    public const string Row = "dashboard";

    public async Task<DashboardLayout> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var value = await db.ValueAsync<string>("SELECT value FROM settings WHERE name = @name", new { name = Row }).ConfigureAwait(false);
        if (value is null)
        {
            return DashboardLayout.Default;
        }

        try
        {
            var saved = DocumentJson.Read<DashboardLayout>(value);
            if (saved.Widgets is null)
            {
                return DashboardLayout.Default;
            }
            var known = saved.WithoutUnknown();

            return (await validator.ValidateAsync(known, cancellationToken).ConfigureAwait(false)).IsValid ? known : DashboardLayout.Default;
        }
        catch (JsonException)
        {
            return DashboardLayout.Default;
        }
    }

    /// <summary>Salvează o aranjare deja verificată (<see cref="DashboardLayoutValidator"/>).</summary>
    public async Task SaveAsync(DashboardLayout layout, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO settings (name, value) VALUES (@name, @value::json) ON CONFLICT (name) DO UPDATE SET value = EXCLUDED.value",
            new { name = Row, value = JsonSerializer.Serialize(layout, DocumentJson.Options) }).ConfigureAwait(false);
    }
}
