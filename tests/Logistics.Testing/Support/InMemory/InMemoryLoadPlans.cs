using Logistics.Domain.LoadPlans;
using Logistics.Domain.Shared;

namespace Logistics.Tests.Support.InMemory;

/// <summary>Simulările de încărcare în memorie, ca în bază (<c>DbLoadPlanRepository</c>): o salvare peste o versiune veche e refuzată.</summary>
public sealed class InMemoryLoadPlans : ILoadPlanRepository
{
    private readonly Dictionary<int, LoadPlan> plans = [];

    private int lastId;

    public Task<IReadOnlyList<LoadPlan>> AllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<LoadPlan>>([.. plans.Values.OrderByDescending(plan => plan.SavedAt).ThenByDescending(plan => plan.Id)]);

    public Task<LoadPlan?> FindAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult(plans.GetValueOrDefault(id));

    public Task<LoadPlan> SaveAsync(LoadPlan plan, CancellationToken cancellationToken = default)
    {
        if (plan.Id is { } id && (!plans.TryGetValue(id, out var saved) || saved.Version != plan.Version))
        {
            throw new ConcurrentChangeException($"Simularea {plan.Name} s-a schimbat între timp.");
        }
        var next = plan with { Id = plan.Id ?? ++lastId, Version = plan.Version + 1 };
        plans[next.Id!.Value] = next;

        return Task.FromResult(next);
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult(plans.Remove(id));
}
