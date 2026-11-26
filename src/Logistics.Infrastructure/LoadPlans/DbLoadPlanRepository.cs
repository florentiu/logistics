using Logistics.Domain.LoadPlans;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.LoadPlans;

/// <summary>Simulările de încărcare (load_plans).</summary>
internal sealed class DbLoadPlanRepository(LogisticsDbContext context) : ILoadPlanRepository
{
    public async Task<IReadOnlyList<LoadPlan>> AllAsync(CancellationToken cancellationToken = default) =>
    [
        .. (await context.LoadPlans.OrderByDescending(row => row.SavedAt).ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(row => row.ToPlan()),
    ];

    public async Task<LoadPlan?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        (await context.LoadPlans.FirstOrDefaultAsync(row => row.Id == id, cancellationToken).ConfigureAwait(false))?.ToPlan();

    public async Task<LoadPlan> SaveAsync(LoadPlan plan, CancellationToken cancellationToken = default)
    {
        if (plan.Id is not null)
        {
            // doar peste versiunea citită: altfel s-a salvat (sau s-a șters) între timp
            var saved = plan with { Version = plan.Version + 1 };
            context.LoadPlans.Update(LoadPlanRow.From(saved)).Property(row => row.Version).OriginalValue = plan.Version;
            try
            {
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConcurrentChangeException($"Simularea {plan.Name} s-a schimbat între timp: încarcă din nou pagina.");
            }

            return saved;
        }

        var added = LoadPlanRow.From(plan with { Version = 1 });
        context.LoadPlans.Add(added);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return plan with { Id = checked((int)added.Id), Version = 1 };
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) =>
        await context.LoadPlans.Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
}
