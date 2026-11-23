using System.Text.Json;
using Logistics.Domain.Orders;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Orders;

/// <summary>
/// Comenzile din tabela orders. O comandă ale cărei colete sau linii nu au forma așteptată (scrise
/// greșit de ERP) se lasă deoparte, cu o eroare în jurnal: celelalte comenzi ale zilei merg mai
/// departe (planul, foile, culegerea), în loc să cadă toate odată.
/// </summary>
internal sealed partial class DbOrderRepository(LogisticsDbContext context, ILogger<DbOrderRepository> logger) : IOrderRepository
{
    public async Task<IReadOnlyList<Order>> BetweenAsync(DateTime from, DateTime? to, CancellationToken cancellationToken = default)
    {
        var start = RomanianClock.At(from);
        var end = to is { } until ? RomanianClock.At(until) : (DateTimeOffset?)null;
        var orders = context.Orders.Where(order => order.ReceivedAt >= start);
        if (end is { } before)
        {
            orders = orders.Where(order => order.ReceivedAt < before);
        }
        // după oră, apoi în ordinea în care au fost primite
        var rows = await orders.OrderBy(order => order.ReceivedAt).ThenBy(order => order.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

        return [.. Readable(rows)];
    }

    public async Task<Order?> FindAsync(string number, CancellationToken cancellationToken = default)
    {
        var row = await context.Orders.FirstOrDefaultAsync(order => order.Number == number, cancellationToken).ConfigureAwait(false);

        return row is null ? null : Read(row);
    }

    public async Task<IReadOnlyDictionary<string, Order>> FindManyAsync(IReadOnlyCollection<string> numbers, CancellationToken cancellationToken = default)
    {
        var wanted = numbers.Distinct().ToList();
        var rows = await context.Orders.Where(order => wanted.Contains(order.Number)).OrderBy(order => order.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

        return new OrderedDictionary<string, Order>(Readable(rows).Select(order => KeyValuePair.Create(order.Number, order)));
    }

    private IEnumerable<Order> Readable(IEnumerable<OrderRow> rows)
    {
        foreach (var row in rows)
        {
            if (Read(row) is { } order)
            {
                yield return order;
            }
        }
    }

    private Order? Read(OrderRow row)
    {
        try
        {
            return row.ToRecord().ToOrder();
        }
        catch (JsonException exception)
        {
            Unreadable(logger, row.Number, exception);

            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Comanda {Number} are coletele sau liniile în altă formă decât se așteaptă: a fost lăsată deoparte.")]
    private static partial void Unreadable(ILogger logger, string number, Exception exception);
}
