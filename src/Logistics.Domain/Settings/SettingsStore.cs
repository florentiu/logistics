namespace Logistics.Domain.Settings;

/// <summary>Setările firmei: citire peste valorile implicite, salvare și resetare.</summary>
public sealed class SettingsStore(ISettingsRepository repository)
{
    public async Task<CompanySettings> LoadAsync(CancellationToken cancellationToken = default) =>
        CompanySettings.From(await repository.LoadAsync(cancellationToken).ConfigureAwait(false) ?? new SettingsDocument());

    public Task SaveAsync(CompanySettings settings, CancellationToken cancellationToken = default) =>
        repository.SaveAsync(settings.ToDocument(), cancellationToken);

    /// <summary>Înapoi la valorile implicite.</summary>
    public Task ResetAsync(CancellationToken cancellationToken = default) => repository.DeleteAsync(cancellationToken);
}
