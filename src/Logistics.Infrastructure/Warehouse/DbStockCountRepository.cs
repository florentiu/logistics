using Logistics.Domain.Warehouse.Counts;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>
/// Inventarele (stock_counts), rafturile lor (stock_count_locations) și produsele numărate
/// (stock_count_lines). Un inventar cu o stare pe care aplicația n-o cunoaște se lasă deoparte.
/// </summary>
internal sealed class DbStockCountRepository(LogisticsDbContext context) : IStockCountRepository
{
    /// <summary>Numele blocării unui inventar (<see cref="LogisticsDbContext.HoldAsync"/>).</summary>
    internal static string LockName(int id) => $"count:{id}";

    private IQueryable<StockCountRow> Counts => context.StockCounts.Include(count => count.Locations).ThenInclude(location => location.Lines).AsSplitQuery();

    public async Task<StockCount?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        (await context.StockCounts.AnyAsync(count => count.Id == id, cancellationToken).ConfigureAwait(false))
            ? (await Counts.FirstAsync(count => count.Id == id, cancellationToken).ConfigureAwait(false)).ToCount()
            : null;

    public async Task<IReadOnlyList<StockCount>> OpenAsync(CancellationToken cancellationToken = default)
    {
        var open = CountStatus.Open.Value;

        return [.. (await Counts.Where(count => count.Status == open).OrderBy(count => count.Id).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.ToCount()).OfType<StockCount>()];
    }

    public async Task<IReadOnlyList<StockCount>> RecentAsync(int take, CancellationToken cancellationToken = default)
    {
        var open = CountStatus.Open.Value;

        return [.. (await Counts.Where(count => count.Status != open).OrderByDescending(count => count.Id).Take(take).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.ToCount()).OfType<StockCount>()];
    }

    public Task<StockCount> AddAsync(StockCount count, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                var row = StockCountRow.From(count);
                context.StockCounts.Add(row);
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return count with { Id = row.Id };
            },
            cancellationToken);

    public Task SaveLocationAsync(int id, CountLocation location, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                var row = await context.StockCountLocations.AsTracking()
                    .FirstAsync(saved => saved.CountId == id && saved.Location == location.Code, cancellationToken).ConfigureAwait(false);
                await context.StockCountLines.Where(line => line.CountLocationId == row.Id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                row.CountedAt = location.CountedAt;
                row.CountedBy = location.CountedBy;
                context.StockCountLines.AddRange(location.Lines.Select((line, index) =>
                {
                    var saved = StockCountLineRow.From(line, index);
                    saved.CountLocationId = row.Id;
                    return saved;
                }));
            },
            cancellationToken);

    public Task SaveStatusAsync(int id, CountStatus status, DateTimeOffset at, string by, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            () => context.StockCounts.Where(count => count.Id == id).ExecuteUpdateAsync(
                set => set.SetProperty(count => count.Status, status.Value).SetProperty(count => count.ClosedAt, at).SetProperty(count => count.ClosedBy, by),
                cancellationToken),
            cancellationToken);

    public Task HoldAsync(int id, CancellationToken cancellationToken = default) => context.HoldAsync([LockName(id)], cancellationToken);
}
