using Tms.Orders;
using Tms.Shared;

namespace Tms.Tests.Support.InMemory;

public sealed class InMemoryOrders : IOrderRepository
{
    private readonly List<Order> orders;

    /// <param name="rows">Rânduri ca în tabela orders.</param>
    public InMemoryOrders(IEnumerable<Row>? rows = null) =>
        orders = [.. (rows ?? []).OrderBy(r => r.GetDateTime("received_at")).Select(Order.FromRow)];

    public Task<Order?> FindAsync(string number, CancellationToken cancellationToken = default) =>
        Task.FromResult(orders.FirstOrDefault(o => o.Number == number));

    public Task<IReadOnlyDictionary<string, Order>> FindManyAsync(IReadOnlyCollection<string> numbers, CancellationToken cancellationToken = default)
    {
        var found = new OrderedDictionary<string, Order>();
        foreach (var order in orders.Where(o => numbers.Contains(o.Number)))
        {
            found.TryAdd(order.Number, order);
        }

        return Task.FromResult<IReadOnlyDictionary<string, Order>>(found);
    }

    public Task<IReadOnlyList<Order>> BetweenAsync(DateTime from, DateTime? to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Order>>([.. orders.Where(o => o.ReceivedAt >= from && (to is null || o.ReceivedAt < to))]);
}
