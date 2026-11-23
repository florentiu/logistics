using System.Globalization;
using Dapper;
using Logistics.Domain.Orders;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Orders;

/// <summary>Căutarea în comenzi (<see cref="IOrderSearch"/>), pe tabela orders.</summary>
internal sealed class OrderSearch(Database database) : IOrderSearch
{
    public async Task<IReadOnlyList<OrderRecord>> FindAsync(OrderQuery query, OrderSort sort, int? limit = null, long offset = 0, CancellationToken cancellationToken = default)
    {
        var (where, parameters) = Where(query);
        var orderBy = sort switch
        {
            OrderSort.Newest => "received_at DESC, id DESC",
            OrderSort.Oldest => "received_at, id",
            OrderSort.ExactNumberFirst => "CASE WHEN LOWER(number) = LOWER(@exact) THEN 0 ELSE 1 END, received_at DESC, id DESC",
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
        };
        parameters.Add("exact", query.Text ?? "");
        var top = limit is { } n ? string.Create(CultureInfo.InvariantCulture, $" LIMIT {n}") : "";
        var skip = offset > 0 ? string.Create(CultureInfo.InvariantCulture, $" OFFSET {offset}") : "";

        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.QueryAsync<OrderRecord>($"SELECT * FROM orders WHERE {where} ORDER BY {orderBy}{top}{skip}", parameters).ConfigureAwait(false);
    }

    public async Task<OrderTotals> TotalsAsync(OrderQuery query, CancellationToken cancellationToken = default)
    {
        var (where, parameters) = Where(query);

        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        // pe constructorul lui OrderTotals: coloanele cu numele parametrilor
        return (await db.FirstOrDefaultAsync<OrderTotals>(
            $"SELECT COUNT(*)::int AS orders, COALESCE(SUM(parcels), 0)::bigint AS parcels, COALESCE(SUM(volume_m3), 0) AS volumem3 FROM orders WHERE {where}",
            parameters).ConfigureAwait(false))!;
    }

    // condiția SQL și parametrii ei; o condiție lipsă sau goală nu filtrează
    private static (string Where, DynamicParameters Parameters) Where(OrderQuery query)
    {
        List<string> where = [];
        var parameters = new DynamicParameters();
        if (query.Day is { } day)
        {
            var (start, end) = RomanianClock.Day(day);
            where.Add("received_at >= @start AND received_at < @end");
            parameters.Add("start", start);
            parameters.Add("end", end);
        }
        if (query.From is { } from)
        {
            where.Add("received_at >= @from");
            parameters.Add("from", from);
        }
        if (query.To is { } to)
        {
            where.Add("received_at < @to");
            parameters.Add("to", to);
        }
        if (!string.IsNullOrEmpty(query.Text))
        {
            where.Add("(number ILIKE @pattern OR client ILIKE @pattern OR city ILIKE @pattern)");
            parameters.Add("pattern", SqlText.Contains(query.Text));
        }
        if (!string.IsNullOrEmpty(query.Zone))
        {
            where.Add("zone = @zone");
            parameters.Add("zone", query.Zone);
        }
        if (query.Numbers is { } numbers)
        {
            where.Add("number = ANY(@numbers)");
            parameters.Add("numbers", numbers.ToArray());
        }

        return (where.Count > 0 ? string.Join(" AND ", where) : "TRUE", parameters);
    }
}
