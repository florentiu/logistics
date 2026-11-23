namespace Logistics.Domain.Loading;

/// <summary>Încărcăturile încărcate, pe planuri.</summary>
public interface ILoadRepository
{
    /// <summary>Ce s-a încărcat din planul zilei date, după cheia încărcăturii.</summary>
    Task<IReadOnlyDictionary<string, Loaded>> OnAsync(DateOnly planDate, CancellationToken cancellationToken = default);

    Task SaveAsync(Loaded loaded, CancellationToken cancellationToken = default);
}
