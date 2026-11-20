using Tms.Planning;
using Tms.Transport;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Planning.Infrastructure;

/// <summary>Mutările (order_moves) și planurile confirmate (plans + plan_items).</summary>
public sealed class DbPlanRepository(Database database) : IPlanRepository
{
    public async Task<IReadOnlyDictionary<string, MoveTarget>> MovesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync("SELECT order_number, target FROM order_moves").ConfigureAwait(false);

        var moves = new OrderedDictionary<string, MoveTarget>();
        foreach (var row in rows)
        {
            if (MoveTarget.Parse(row.GetString("target")) is { } move)
            {
                moves[row.GetString("order_number")] = move;
            }
        }

        return moves;
    }

    public async Task SaveMoveAsync(string orderNumber, MoveTarget target, DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            INSERT INTO order_moves (order_number, target, moved_at) VALUES (@orderNumber, @target, @at)
            ON CONFLICT (order_number) DO UPDATE SET target = EXCLUDED.target, moved_at = EXCLUDED.moved_at
            """,
            new { orderNumber, target = target.ToString(), at = DbValues.Local(at) }).ConfigureAwait(false);
    }

    public async Task DeleteMoveAsync(string orderNumber, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync("DELETE FROM order_moves WHERE order_number = @orderNumber", new { orderNumber }).ConfigureAwait(false);
    }

    public async Task ClearMovesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync("DELETE FROM order_moves").ConfigureAwait(false);
    }

    public async Task<DateTimeOffset?> ConfirmedAtAsync(DateOnly planDate, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.RowAsync("SELECT confirmed_at FROM plans WHERE plan_date = @day", new { day = DbValues.Day(planDate) }).ConfigureAwait(false);

        return row?.GetTime("confirmed_at");
    }

    public async Task SaveSnapshotAsync(DateOnly planDate, DateTimeOffset at, IReadOnlyList<PlannedOrder> orders, CancellationToken cancellationToken = default)
    {
        var day = DbValues.Day(planDate);
        await using var db = await database.BeginAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync("DELETE FROM plan_items WHERE plan_date = @day", new { day }).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            INSERT INTO plans (plan_date, confirmed_at) VALUES (@day, @at)
            ON CONFLICT (plan_date) DO UPDATE SET confirmed_at = EXCLUDED.confirmed_at
            """,
            new { day, at = DbValues.Local(at) }).ConfigureAwait(false);
        // toate rândurile dintr-o comandă, în ordinea planului (id-urile cresc la fel)
        await db.ExecuteAsync(
            """
            INSERT INTO plan_items (plan_date, order_number, method, vehicle_id, stop, reason)
            SELECT @day, item.number, item.method, item.vehicle, item.stop, item.reason
            FROM unnest(@numbers, @methods, @vehicles, @stops, @reasons) WITH ORDINALITY AS item (number, method, vehicle, stop, reason, position)
            ORDER BY item.position
            """,
            new
            {
                day,
                numbers = orders.Select(o => o.Order.Number).ToArray(),
                methods = orders.Select(o => o.Lane).ToArray(), // flota, neplanificat sau transportatorul
                vehicles = orders.Select(o => o.VehicleId).ToArray(),
                stops = orders.Select(o => o.Stop).ToArray(),
                reasons = orders.Select(o => o.Reason).ToArray(),
            }).ConfigureAwait(false);
        await db.CommitAsync().ConfigureAwait(false);
    }

    public async Task DeleteSnapshotAsync(DateOnly planDate, CancellationToken cancellationToken = default)
    {
        await using var db = await database.BeginAsync(cancellationToken).ConfigureAwait(false);
        var day = DbValues.Day(planDate);
        await db.ExecuteAsync("DELETE FROM plan_items WHERE plan_date = @day", new { day }).ConfigureAwait(false);
        await db.ExecuteAsync("DELETE FROM plans WHERE plan_date = @day", new { day }).ConfigureAwait(false);
        await db.CommitAsync().ConfigureAwait(false);
    }

    public async Task<DateOnly?> LastConfirmedDayAsync(DateOnly until, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var day = await db.ValueAsync<string>("SELECT max(plan_date) FROM plans WHERE plan_date <= @until", new { until = DbValues.Day(until) }).ConfigureAwait(false);

        return day is null ? null : DbValues.ParseDay(day);
    }

    public async Task<IReadOnlyList<PlanItem>> ConfirmedItemsAsync(DateOnly planDate, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync("SELECT * FROM plan_items WHERE plan_date = @day ORDER BY id", new { day = DbValues.Day(planDate) }).ConfigureAwait(false);

        return [.. rows.Select(row => new PlanItem(row.GetString("order_number"), row.GetString("method"), row.GetStringOrNull("vehicle_id"), row.GetInt32OrNull("stop")))];
    }

    public async Task<IReadOnlyDictionary<string, ConfirmedLane>> ConfirmedLanesAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            "SELECT order_number, method, reason FROM plan_items WHERE order_number = ANY(@numbers) ORDER BY id",
            new { numbers = orderNumbers.ToArray() }).ConfigureAwait(false);

        var found = new OrderedDictionary<string, ConfirmedLane>();
        foreach (var row in rows)
        {
            var lane = row.GetString("method");
            if (Carriers.IsLane(lane)) // o metodă care nu mai există (date vechi) se lasă deoparte
            {
                found[row.GetString("order_number")] = new ConfirmedLane(lane, row.GetString("reason"));
            }
        }

        return found;
    }

    public async Task<IReadOnlyList<string>> ConfirmedNumbersInAsync(string lane, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.ValuesAsync<string>("SELECT order_number FROM plan_items WHERE method = @lane ORDER BY id", new { lane }).ConfigureAwait(false);
    }
}
