using Tms.Orders;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Orders.Infrastructure;

/// <summary>Comenzile din tabela orders.</summary>
public sealed class DbOrderRepository(Database database) : IOrderRepository
{
    public async Task<IReadOnlyList<Order>> BetweenAsync(DateTime from, DateTime? to, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var until = to is not null ? " AND received_at < @to" : "";
        var rows = await db.QueryAsync<OrderRecord>(
            // id după oră: la aceeași oră, ordinea în care au fost primite
            $"SELECT * FROM orders WHERE received_at >= @from{until} ORDER BY received_at, id",
            new { from = RomanianClock.At(from), to = to is { } end ? RomanianClock.At(end) : (DateTimeOffset?)null }).ConfigureAwait(false);

        return [.. rows.Select(row => row.ToOrder())];
    }

    public async Task<Order?> FindAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.FirstOrDefaultAsync<OrderRecord>("SELECT * FROM orders WHERE number = @number", new { number }).ConfigureAwait(false);

        return row?.ToOrder();
    }

    public async Task<IReadOnlyDictionary<string, Order>> FindManyAsync(IReadOnlyCollection<string> numbers, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<OrderRecord>(
            "SELECT * FROM orders WHERE number = ANY(@numbers) ORDER BY id",
            new { numbers = numbers.Distinct().ToArray() }).ConfigureAwait(false);

        return new OrderedDictionary<string, Order>(rows.Select(row => KeyValuePair.Create(row.Number, row.ToOrder())));
    }
}
