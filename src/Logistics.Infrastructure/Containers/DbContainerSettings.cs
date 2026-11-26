using System.Text.Json;
using Logistics.Domain.Containers;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;
using Logistics.Infrastructure.Settings;

namespace Logistics.Infrastructure.Containers;

/// <summary>
/// Alegerea surselor de containere: documentul json din rândul „containers” al tabelei settings,
/// separat de setările firmei (salvarea lor trece prin planificare, a surselor nu).
/// </summary>
internal sealed class DbContainerSettings(LogisticsDbContext context) : IContainerSettings
{
    public const string Row = "containers";

    public async Task<ContainerSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        var value = await context.Settings.Where(setting => setting.Name == Row).Select(setting => setting.Value).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return value is null ? ContainerSettings.None : JsonSerializer.Deserialize<ContainerSettings>(value, DocumentJson.Options) ?? ContainerSettings.None;
    }

    public Task SaveAsync(ContainerSettings settings, CancellationToken cancellationToken = default) =>
        context.AddOrUpdateAsync(new SettingRow { Name = Row, Value = DbJson.Text(JsonSerializer.SerializeToNode(settings, DocumentJson.Options)!) }, cancellationToken);
}
