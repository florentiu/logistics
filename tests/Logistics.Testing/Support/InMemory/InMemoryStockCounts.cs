using Logistics.Domain.Warehouse.Counts;

namespace Logistics.Tests.Support.InMemory;

/// <summary>Inventarele în memorie, ca în bază (<c>DbStockCountRepository</c>): id-uri de la 1, rafturile în ordinea lor.</summary>
public sealed class InMemoryStockCounts : IStockCountRepository
{
    private readonly List<StockCount> counts = [];

    /// <summary>De câte ori s-a ținut pe loc un inventar.</summary>
    public int Holds { get; private set; }

    public Task<StockCount?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult(counts.FirstOrDefault(count => count.Id == id));

    public Task<IReadOnlyList<StockCount>> OpenAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockCount>>([.. counts.Where(count => count.Status == CountStatus.Open)]);

    public Task<IReadOnlyList<StockCount>> RecentAsync(int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockCount>>([.. counts.Where(count => count.Status != CountStatus.Open).Reverse().Take(take)]);

    public Task<StockCount> AddAsync(StockCount count, CancellationToken cancellationToken = default)
    {
        var saved = count with { Id = counts.Count + 1 };
        counts.Add(saved);

        return Task.FromResult(saved);
    }

    public Task SaveLocationAsync(int id, CountLocation location, CancellationToken cancellationToken = default)
    {
        Replace(id, count => count with { Locations = [.. count.Locations.Select(l => l.Code == location.Code ? location : l)] });

        return Task.CompletedTask;
    }

    public Task SaveStatusAsync(int id, CountStatus status, DateTimeOffset at, string by, CancellationToken cancellationToken = default)
    {
        Replace(id, count => count with { Status = status, ClosedAt = at, ClosedBy = by });

        return Task.CompletedTask;
    }

    public Task HoldAsync(int id, CancellationToken cancellationToken = default)
    {
        Holds++;

        return Task.CompletedTask;
    }

    private void Replace(int id, Func<StockCount, StockCount> change)
    {
        var index = counts.FindIndex(count => count.Id == id);
        counts[index] = change(counts[index]);
    }
}
