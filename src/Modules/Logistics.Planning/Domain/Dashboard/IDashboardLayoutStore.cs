namespace Logistics.Planning.Domain.Dashboard;

/// <summary>
/// Unde se păstrează aranjarea panoului principal. Implementarea e în <c>Infrastructure/</c>
/// (<c>DbDashboardLayoutStore</c>, în tabela settings).
/// </summary>
public interface IDashboardLayoutStore
{
    /// <summary>Aranjarea salvată; null dacă nu e niciuna sau dacă documentul nu se mai poate citi.</summary>
    Task<DashboardLayout?> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(DashboardLayout layout, CancellationToken cancellationToken = default);
}
