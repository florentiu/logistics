using System.Text.Json;
using Logistics.Kernel;
using Logistics.Orders.Domain;
using Logistics.Platform.Data;
using Microsoft.Extensions.Logging;

namespace Logistics.Orders.Infrastructure;

/// <summary>
/// Comenzile din tabela orders. O comandă ale cărei colete sau linii nu au forma așteptată (scrise
/// greșit de ERP) se lasă deoparte, cu o eroare în jurnal: celelalte comenzi ale zilei merg mai
/// departe (planul, foile, culegerea), în loc să cadă toate odată.
/// </summary>
public sealed partial class DbOrderRepository(Database database, ILogger<DbOrderRepository> logger) : IOrderRepository
{
    public async Task<IReadOnlyList<Order>> BetweenAsync(DateTime from, DateTime? to, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var until = to is not null ? " AND received_at < @to" : "";
        var rows = await db.QueryAsync<OrderRecord>(
            // id după oră: la aceeași oră, ordinea în care au fost primite
            $"SELECT * FROM orders WHERE received_at >= @from{until} ORDER BY received_at, id",
            new { from = RomanianClock.At(from), to = to is { } end ? RomanianClock.At(end) : (DateTimeOffset?)null }).ConfigureAwait(false);

        return [.. Readable(rows)];
    }

    public async Task<Order?> FindAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.FirstOrDefaultAsync<OrderRecord>("SELECT * FROM orders WHERE number = @number", new { number }).ConfigureAwait(false);

        return row is null ? null : Read(row);
    }

    public async Task<IReadOnlyDictionary<string, Order>> FindManyAsync(IReadOnlyCollection<string> numbers, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<OrderRecord>(
            "SELECT * FROM orders WHERE number = ANY(@numbers) ORDER BY id",
            new { numbers = numbers.Distinct().ToArray() }).ConfigureAwait(false);

        return new OrderedDictionary<string, Order>(Readable(rows).Select(order => KeyValuePair.Create(order.Number, order)));
    }

    private IEnumerable<Order> Readable(IEnumerable<OrderRecord> rows)
    {
        foreach (var row in rows)
        {
            if (Read(row) is { } order)
            {
                yield return order;
            }
        }
    }

    private Order? Read(OrderRecord row)
    {
        try
        {
            return row.ToOrder();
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
