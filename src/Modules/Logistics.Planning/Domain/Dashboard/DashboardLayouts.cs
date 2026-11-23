namespace Logistics.Planning.Domain.Dashboard;

/// <summary>
/// Aranjarea panoului principal, pentru toată firma. Fără una salvată, sau cu una care nu mai e
/// validă (un widget scos din aplicație, alte dimensiuni), aranjarea implicită.
/// </summary>
public sealed class DashboardLayouts(IDashboardLayoutStore store, DashboardLayoutValidator validator)
{
    public async Task<DashboardLayout> LoadAsync(CancellationToken cancellationToken = default)
    {
        var saved = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (saved?.Widgets is null)
        {
            return DashboardLayout.Default;
        }
        var known = saved.WithoutUnknown();

        return (await validator.ValidateAsync(known, cancellationToken).ConfigureAwait(false)).IsValid ? known : DashboardLayout.Default;
    }

    /// <summary>Salvează o aranjare deja verificată (<see cref="DashboardLayoutValidator"/>).</summary>
    public Task SaveAsync(DashboardLayout layout, CancellationToken cancellationToken = default) =>
        store.SaveAsync(layout, cancellationToken);
}
