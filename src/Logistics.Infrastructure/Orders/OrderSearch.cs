using Logistics.Domain.Orders;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Orders;

/// <summary>Căutarea în comenzi (<see cref="IOrderSearch"/>): textul se caută fără să conteze literele mari.</summary>
internal sealed class OrderSearch(LogisticsDbContext context) : IOrderSearch
{
    public async Task<IReadOnlyList<OrderRecord>> FindAsync(OrderQuery query, OrderSort sort, int? limit = null, long offset = 0, CancellationToken cancellationToken = default)
    {
        var orders = Matching(query);
        var sorted = sort switch
        {
            OrderSort.Newest => orders.OrderByDescending(order => order.ReceivedAt).ThenByDescending(order => order.Id),
            OrderSort.Oldest => orders.OrderBy(order => order.ReceivedAt).ThenBy(order => order.Id),
            OrderSort.ExactNumberFirst => orders
                .OrderBy(TextSearch.ExactFirst<OrderRow>(query.Text ?? "", order => order.Number))
                .ThenByDescending(order => order.ReceivedAt)
                .ThenByDescending(order => order.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
        };
        var page = sorted.Skip(checked((int)offset));

        return [.. (await (limit is { } count ? page.Take(count) : page).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.ToRecord())];
    }

    public async Task<OrderTotals> TotalsAsync(OrderQuery query, CancellationToken cancellationToken = default) =>
        // toate comenzile găsite, într-un singur grup; niciuna: niciun grup
        await Matching(query)
            .GroupBy(_ => 1)
            .Select(all => new OrderTotals(all.Count(), all.Sum(order => (long)order.Parcels), all.Sum(order => order.VolumeM3)))
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false)
        ?? new OrderTotals(0, 0, 0);

    // o condiție lipsă sau goală nu filtrează
    private IQueryable<OrderRow> Matching(OrderQuery query)
    {
        var orders = context.Orders.AsQueryable();
        if (query.Day is { } day)
        {
            var (start, end) = RomanianClock.Day(day);
            orders = orders.Where(order => order.ReceivedAt >= start && order.ReceivedAt < end);
        }
        if (query.From is { } from)
        {
            orders = orders.Where(order => order.ReceivedAt >= from);
        }
        if (query.To is { } to)
        {
            orders = orders.Where(order => order.ReceivedAt < to);
        }
        if (!string.IsNullOrEmpty(query.Text))
        {
            orders = orders.Where(TextSearch.AnyContains<OrderRow>(query.Text, order => order.Number, order => order.Client, order => order.City));
        }
        if (!string.IsNullOrEmpty(query.Zone))
        {
            var zone = query.Zone;
            orders = orders.Where(order => order.Zone == zone);
        }
        if (query.Numbers is { } numbers)
        {
            var wanted = numbers.ToList();
            orders = orders.Where(order => wanted.Contains(order.Number));
        }

        return orders;
    }
}
