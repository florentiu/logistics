namespace Logistics.Domain.Settings;

/// <summary>Setările firmei, salvate ca un singur document (<see cref="SettingsDocument"/>).</summary>
public interface ISettingsRepository
{
    /// <summary>Documentul salvat, sau null dacă nu s-a salvat nimic (valorile implicite).</summary>
    Task<SettingsDocument?> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(SettingsDocument settings, CancellationToken cancellationToken = default);

    /// <summary>Revine la valorile implicite.</summary>
    Task DeleteAsync(CancellationToken cancellationToken = default);
}
