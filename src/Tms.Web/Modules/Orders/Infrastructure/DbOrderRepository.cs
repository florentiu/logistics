using Tms.Orders;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Orders.Infrastructure;

/// <summary>Comenzile din tabela orders.</summary>
public sealed class DbOrderRepository(Database database) : IOrderRepository
{
    public async Task<IReadOnlyList<Order>> BetweenAsync(DateTime from, DateTime? to, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var until = to is { } end ? " AND received_at < @to" : "";
        var rows = await db.RowsAsync(
            // id după oră: la aceeași oră, ordinea în care au fost primite
            $"SELECT * FROM orders WHERE received_at >= @from{until} ORDER BY received_at, id",
            new { from = DbValues.Local(from), to = to is { } time ? DbValues.Local(time) : (DateTime?)null }).ConfigureAwait(false);

        return [.. rows.Select(Order.FromRow)];
    }

    public async Task<Order?> FindAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.RowAsync("SELECT * FROM orders WHERE number = @number ORDER BY id LIMIT 1", new { number }).ConfigureAwait(false);

        return row is null ? null : Order.FromRow(row);
    }

    public async Task<IReadOnlyDictionary<string, Order>> FindManyAsync(IReadOnlyCollection<string> numbers, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            "SELECT * FROM orders WHERE number = ANY(@numbers) ORDER BY id",
            new { numbers = numbers.Distinct().ToArray() }).ConfigureAwait(false);

        var found = new OrderedDictionary<string, Order>();
        foreach (var row in rows)
        {
            found.TryAdd(row.GetString("number"), Order.FromRow(row)); // ca FindAsync: primul primit
        }

        return found;
    }
}
