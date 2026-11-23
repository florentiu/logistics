using System.Text.Json;
using Logistics.Domain.Planning.Dashboard;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;
using Logistics.Infrastructure.Settings;

namespace Logistics.Infrastructure.Planning;

/// <summary>Aranjarea panoului principal (<see cref="IDashboardLayoutStore"/>): documentul json din rândul „dashboard” al tabelei settings.</summary>
internal sealed class DbDashboardLayoutStore(LogisticsDbContext context) : IDashboardLayoutStore
{
    public const string Row = "dashboard";

    public async Task<DashboardLayout?> LoadAsync(CancellationToken cancellationToken = default)
    {
        var value = await context.Settings.Where(setting => setting.Name == Row).Select(setting => setting.Value).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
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

    public Task SaveAsync(DashboardLayout layout, CancellationToken cancellationToken = default) =>
        context.AddOrUpdateAsync(new SettingRow { Name = Row, Value = JsonSerializer.Serialize(layout, DocumentJson.Options) }, cancellationToken);
}
