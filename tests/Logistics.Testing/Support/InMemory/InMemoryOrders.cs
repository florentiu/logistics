using Logistics.Domain.Orders;

namespace Logistics.Tests.Support.InMemory;

public sealed class InMemoryOrders : IOrderRepository
{
    private readonly List<Order> orders;

    /// <param name="received">Comenzile primite (în orice ordine).</param>
    public InMemoryOrders(IEnumerable<Order>? received = null) =>
        orders = [.. (received ?? []).OrderBy(o => o.ReceivedAt)];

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
