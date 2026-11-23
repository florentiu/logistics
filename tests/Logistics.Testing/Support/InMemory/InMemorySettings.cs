using Logistics.Settings.Domain;

namespace Logistics.Tests.Support.InMemory;

/// <summary>Setările salvate, în memorie (documentul e imuabil, ca o copie din bază).</summary>
public sealed class InMemorySettings : ISettingsRepository
{
    private SettingsDocument? saved;

    public Task<SettingsDocument?> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(saved);

    public Task SaveAsync(SettingsDocument settings, CancellationToken cancellationToken = default)
    {
        saved = settings;

        return Task.CompletedTask;
    }

    public Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        saved = null;

        return Task.CompletedTask;
    }
}
