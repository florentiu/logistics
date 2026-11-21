namespace Logistics.Settings;

/// <summary>Setările firmei, salvate: citite peste valorile implicite, salvate, șterse, logo-ul.</summary>
public sealed class SettingsStore(ISettingsRepository repository, TimeProvider clock)
{
    public async Task<CompanySettings> LoadAsync(CancellationToken cancellationToken = default) =>
        CompanySettings.From(await repository.LoadAsync(cancellationToken).ConfigureAwait(false) ?? new SettingsDocument());

    public Task SaveAsync(CompanySettings settings, CancellationToken cancellationToken = default) =>
        repository.SaveAsync(settings.ToDocument(), cancellationToken);

    /// <summary>Înapoi la valorile implicite (și fără logo).</summary>
    public Task ResetAsync(CancellationToken cancellationToken = default) => repository.DeleteAsync(cancellationToken);

    /// <summary>Schimbă doar logo-ul (<paramref name="file"/> = numele fișierului salvat, gol = fără logo).</summary>
    public async Task SetLogoAsync(string file, CancellationToken cancellationToken = default)
    {
        var settings = await LoadAsync(cancellationToken).ConfigureAwait(false);
        var version = file == "" ? 0 : clock.GetUtcNow().ToUnixTimeSeconds();

        await SaveAsync(settings.WithCompany(settings.Company.WithLogo(file, version)), cancellationToken).ConfigureAwait(false);
    }
}
