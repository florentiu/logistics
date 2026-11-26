namespace Logistics.Domain.Containers;

/// <summary>Containerele urmărite și evenimentele lor.</summary>
public interface IContainerRepository
{
    Task<TrackedContainer?> FindAsync(ContainerNumber number, CancellationToken cancellationToken = default);

    /// <summary>Toate: cele urmărite întâi, apoi după ETA (cele fără ETA la urmă).</summary>
    Task<IReadOnlyList<TrackedContainer>> AllAsync(CancellationToken cancellationToken = default);

    /// <summary>Cele de întrebat acum (<see cref="TrackedContainer.IsDue"/>).</summary>
    Task<IReadOnlyList<TrackedContainer>> DueAsync(DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>Câte containere a luat sursa de la momentul dat (pentru limita ei lunară).</summary>
    Task<int> TakenSinceAsync(string source, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Salvează și îl întoarce cu id (unul nou îl primește acum) și cu versiunea următoare.</summary>
    /// <exception cref="Shared.ConcurrentChangeException">
    /// Containerul din bază nu mai e la versiunea <see cref="TrackedContainer.Version"/>: s-a salvat
    /// între timp. Nu se salvează nimic.
    /// </exception>
    Task<TrackedContainer> SaveAsync(TrackedContainer container, CancellationToken cancellationToken = default);

    /// <summary>Evenimentele containerului devin cele date (ultimul răspuns al sursei e adevărul).</summary>
    Task ReplaceEventsAsync(int containerId, IReadOnlyList<ContainerEvent> events, CancellationToken cancellationToken = default);

    /// <summary>Evenimentele containerelor date, fiecare listă în ordinea orelor.</summary>
    Task<IReadOnlyDictionary<int, IReadOnlyList<ContainerEvent>>> EventsAsync(IReadOnlyCollection<int> containerIds, CancellationToken cancellationToken = default);
}
