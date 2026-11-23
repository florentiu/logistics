using System.Text.Json;
using Logistics.Domain.Settings;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Settings;

/// <summary>Setările firmei: documentul json din rândul „planning” al tabelei settings.</summary>
internal sealed class DbSettingsRepository(LogisticsDbContext context) : ISettingsRepository
{
    /// <summary>Numele rândului: setările firmei (planificarea, transportatorii, depozitul).</summary>
    public const string Planning = "planning";

    public async Task<SettingsDocument?> LoadAsync(CancellationToken cancellationToken = default)
    {
        var value = await context.Settings.Where(setting => setting.Name == Planning).Select(setting => setting.Value).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return value is null ? null : JsonSerializer.Deserialize<SettingsDocument>(value, SettingsDocument.Json);
    }

    public Task SaveAsync(SettingsDocument settings, CancellationToken cancellationToken = default) =>
        context.AddOrUpdateAsync(new SettingRow { Name = Planning, Value = DbJson.Text(JsonSerializer.SerializeToNode(settings, SettingsDocument.Json)!) }, cancellationToken);

    public Task DeleteAsync(CancellationToken cancellationToken = default) =>
        context.Settings.Where(setting => setting.Name == Planning).ExecuteDeleteAsync(cancellationToken);
}
