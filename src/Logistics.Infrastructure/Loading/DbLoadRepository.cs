using Logistics.Domain.Loading;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Loading;

/// <summary>Încărcăturile încărcate (tabela loads).</summary>
internal sealed class DbLoadRepository(LogisticsDbContext context) : ILoadRepository
{
    public async Task<IReadOnlyDictionary<string, Loaded>> OnAsync(DateOnly planDate, CancellationToken cancellationToken = default)
    {
        var rows = await context.Loads.Where(load => load.PlanDate == planDate).OrderBy(load => load.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

        return new OrderedDictionary<string, Loaded>(rows.Select(row => KeyValuePair.Create(row.LoadKey, row.ToLoaded())));
    }

    public async Task SaveAsync(Loaded loaded, CancellationToken cancellationToken = default)
    {
        context.Loads.Add(LoadRow.From(loaded));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
