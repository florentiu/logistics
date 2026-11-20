using System.Text.Json.Nodes;

namespace Tms.Settings;

/// <summary>Setările firmei, salvate ca un singur document JSON.</summary>
public interface ISettingsRepository
{
    /// <summary>Setările salvate; un obiect gol dacă nu s-a salvat nimic.</summary>
    Task<JsonObject> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(JsonObject settings, CancellationToken cancellationToken = default);

    /// <summary>Revine la valorile implicite.</summary>
    Task DeleteAsync(CancellationToken cancellationToken = default);
}
