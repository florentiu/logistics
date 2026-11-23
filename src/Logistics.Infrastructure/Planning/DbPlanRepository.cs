using Logistics.Domain.Planning;
using Logistics.Domain.Settings.Transport;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Planning;

/// <summary>Mutările (order_moves) și planurile confirmate (plans + plan_items).</summary>
internal sealed class DbPlanRepository(LogisticsDbContext context) : IPlanRepository
{
    public async Task<IReadOnlyDictionary<string, MoveTarget>> MovesAsync(CancellationToken cancellationToken = default)
    {
        var rows = await context.OrderMoves.ToListAsync(cancellationToken).ConfigureAwait(false);

        var moves = new OrderedDictionary<string, MoveTarget>();
        foreach (var row in rows)
        {
            if (row.ToTarget() is { } move)
            {
                moves[row.OrderNumber] = move;
            }
        }

        return moves;
    }

    public Task SaveMoveAsync(string orderNumber, MoveTarget target, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        context.AddOrUpdateAsync(OrderMoveRow.From(orderNumber, target, at), cancellationToken);

    public Task DeleteMoveAsync(string orderNumber, CancellationToken cancellationToken = default) =>
        context.OrderMoves.Where(move => move.OrderNumber == orderNumber).ExecuteDeleteAsync(cancellationToken);

    public Task ClearMovesAsync(CancellationToken cancellationToken = default) =>
        context.OrderMoves.ExecuteDeleteAsync(cancellationToken);

    public async Task<DateTimeOffset?> ConfirmedAtAsync(DateOnly planDate, CancellationToken cancellationToken = default) =>
        (await context.Plans.FirstOrDefaultAsync(plan => plan.PlanDate == planDate, cancellationToken).ConfigureAwait(false))?.ConfirmedAt;

    public Task SaveSnapshotAsync(DateOnly planDate, DateTimeOffset at, IReadOnlyList<PlannedOrder> orders, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                await context.PlanItems.Where(item => item.PlanDate == planDate).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                await context.AddOrUpdateAsync(new PlanRow { PlanDate = planDate, ConfirmedAt = at }, cancellationToken).ConfigureAwait(false);
                // toate comenzile, în ordinea planului
                context.PlanItems.AddRange(orders.Select((order, index) => PlanItemRow.From(planDate, index + 1, order)));
            },
            cancellationToken);

    public Task DeleteSnapshotAsync(DateOnly planDate, CancellationToken cancellationToken = default) =>
        // cu rândurile lui (plan_items pleacă odată cu planul)
        context.Plans.Where(plan => plan.PlanDate == planDate).ExecuteDeleteAsync(cancellationToken);

    public Task<DateOnly?> LastConfirmedDayAsync(DateOnly until, CancellationToken cancellationToken = default) =>
        context.Plans.Where(plan => plan.PlanDate <= until).MaxAsync(plan => (DateOnly?)plan.PlanDate, cancellationToken);

    public async Task<IReadOnlyList<PlanItem>> ConfirmedItemsAsync(DateOnly planDate, CancellationToken cancellationToken = default) =>
        await context.PlanItems
            .Where(item => item.PlanDate == planDate)
            .OrderBy(item => item.Position)
            .Select(item => item.ToItem())
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<string, ConfirmedLane>> ConfirmedLanesAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default)
    {
        var numbers = orderNumbers.ToList();
        // în ordinea salvării: planul confirmat ultimul are ultimul cuvânt
        var rows = await context.PlanItems.Where(item => numbers.Contains(item.OrderNumber)).OrderBy(item => item.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

        var found = new OrderedDictionary<string, ConfirmedLane>();
        foreach (var row in rows)
        {
            if (Carriers.IsLane(row.Method)) // un transportator scos între timp din Setări se lasă deoparte
            {
                found[row.OrderNumber] = row.ToLane();
            }
        }

        return found;
    }

    public async Task<IReadOnlyList<string>> ConfirmedNumbersInAsync(string lane, CancellationToken cancellationToken = default) =>
        await context.PlanItems
            .Where(item => item.Method == lane)
            .OrderBy(item => item.Id)
            .Select(item => item.OrderNumber)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
}
