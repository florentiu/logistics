using Logistics.Domain.Planning;

namespace Logistics.Tests.Support.InMemory;

public sealed class InMemoryPlans : IPlanRepository
{
    private readonly OrderedDictionary<string, MoveTarget> moves = [];

    /// <summary>Zi → confirmat la.</summary>
    private readonly Dictionary<DateOnly, DateTimeOffset> plans = [];

    /// <summary>Zi → ce s-a confirmat, în ordinea confirmărilor.</summary>
    private readonly OrderedDictionary<DateOnly, IReadOnlyList<PlannedOrder>> items = [];

    public Task<IReadOnlyDictionary<string, MoveTarget>> MovesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, MoveTarget>>(new OrderedDictionary<string, MoveTarget>(moves));

    public Task SaveMoveAsync(string orderNumber, MoveTarget target, DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        moves[orderNumber] = target;

        return Task.CompletedTask;
    }

    public Task DeleteMoveAsync(string orderNumber, CancellationToken cancellationToken = default)
    {
        moves.Remove(orderNumber);

        return Task.CompletedTask;
    }

    public Task ClearMovesAsync(CancellationToken cancellationToken = default)
    {
        moves.Clear();

        return Task.CompletedTask;
    }

    public Task<DateTimeOffset?> ConfirmedAtAsync(DateOnly planDate, CancellationToken cancellationToken = default) =>
        Task.FromResult(plans.TryGetValue(planDate, out var at) ? at : (DateTimeOffset?)null);

    public Task SaveSnapshotAsync(DateOnly planDate, DateTimeOffset at, IReadOnlyList<PlannedOrder> orders, CancellationToken cancellationToken = default)
    {
        plans[planDate] = at;
        items[planDate] = orders;

        return Task.CompletedTask;
    }

    public Task DeleteSnapshotAsync(DateOnly planDate, CancellationToken cancellationToken = default)
    {
        plans.Remove(planDate);
        items.Remove(planDate);

        return Task.CompletedTask;
    }

    public Task<DateOnly?> LastConfirmedDayAsync(DateOnly until, CancellationToken cancellationToken = default) =>
        Task.FromResult(plans.Keys.Where(day => day <= until).Select(day => (DateOnly?)day).Max());

    public Task<IReadOnlyList<PlanItem>> ConfirmedItemsAsync(DateOnly planDate, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PlanItem>>(
        [
            .. (items.GetValueOrDefault(planDate) ?? []).Select(o => new PlanItem(o.Order.Number, o.Lane, o.VehicleId, o.Stop, o.Reason)),
        ]);

    public Task<IReadOnlyDictionary<string, ConfirmedLane>> ConfirmedLanesAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default)
    {
        var found = new OrderedDictionary<string, ConfirmedLane>();
        foreach (var item in Confirmed().Where(i => orderNumbers.Contains(i.Order.Number)))
        {
            found[item.Order.Number] = new ConfirmedLane(item.Lane, item.Reason);
        }

        return Task.FromResult<IReadOnlyDictionary<string, ConfirmedLane>>(found);
    }

    public Task<IReadOnlyList<string>> ConfirmedNumbersInAsync(string lane, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>([.. Confirmed().Where(i => i.Lane == lane).Select(i => i.Order.Number)]);

    /// <summary>Tot ce s-a confirmat, zi după zi.</summary>
    private IEnumerable<PlannedOrder> Confirmed() => items.Values.SelectMany(day => day);
}
