namespace Logistics.Domain.LoadPlans;

/// <summary>Simulările de încărcare.</summary>
public interface ILoadPlanRepository
{
    /// <summary>Toate, cele salvate mai recent întâi.</summary>
    Task<IReadOnlyList<LoadPlan>> AllAsync(CancellationToken cancellationToken = default);

    Task<LoadPlan?> FindAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Salvează și o întoarce cu id (una nouă îl primește acum) și cu versiunea următoare.</summary>
    /// <exception cref="Shared.ConcurrentChangeException">
    /// Simularea din bază nu mai e la versiunea <see cref="LoadPlan.Version"/> (s-a salvat între timp)
    /// sau a fost ștearsă. Nu se salvează nimic.
    /// </exception>
    Task<LoadPlan> SaveAsync(LoadPlan plan, CancellationToken cancellationToken = default);

    /// <summary>O șterge; false dacă nu era.</summary>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
