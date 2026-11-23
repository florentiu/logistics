using System.Globalization;
using Dapper;
using Logistics.Domain.Shipping;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Shipping;

/// <summary>Lista expedierilor (<see cref="IShipmentSearch"/>), cu clientul și localitatea comenzii, pe tabelele shipments și orders.</summary>
internal sealed class ShipmentSearch(Database database) : IShipmentSearch
{
    private const string From = "FROM shipments LEFT JOIN orders ON orders.number = shipments.order_number";

    public async Task<IReadOnlyList<ShipmentRecord>> FindAsync(ShipmentQuery query, int? limit = null, long offset = 0, CancellationToken cancellationToken = default)
    {
        var (where, parameters) = Where(query);
        var top = limit is { } n ? string.Create(CultureInfo.InvariantCulture, $" LIMIT {n}") : "";
        var skip = offset > 0 ? string.Create(CultureInfo.InvariantCulture, $" OFFSET {offset}") : "";
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.QueryAsync<ShipmentRecord>(
            $"SELECT shipments.*, orders.client, orders.city, orders.county {From} WHERE {where} ORDER BY shipments.updated_at DESC, shipments.id DESC{top}{skip}",
            parameters).ConfigureAwait(false);
    }

    public async Task<int> CountAsync(ShipmentQuery query, CancellationToken cancellationToken = default)
    {
        var (where, parameters) = Where(query);
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.ValueAsync<int>($"SELECT COUNT(*)::int {From} WHERE {where}", parameters).ConfigureAwait(false);
    }

    // condiția SQL și parametrii ei; o condiție lipsă sau goală nu filtrează
    private static (string Where, DynamicParameters Parameters) Where(ShipmentQuery query)
    {
        List<string> where = ["TRUE"];
        var parameters = new DynamicParameters();
        if (query.Status is { } status)
        {
            where.Add("shipments.status = @status");
            parameters.Add("status", status.Value);
        }
        if (!string.IsNullOrEmpty(query.Carrier))
        {
            where.Add("shipments.carrier_id = @carrier");
            parameters.Add("carrier", query.Carrier);
        }
        if (!string.IsNullOrEmpty(query.Text))
        {
            where.Add("(shipments.order_number ILIKE @pattern OR shipments.awb ILIKE @pattern OR orders.client ILIKE @pattern)");
            parameters.Add("pattern", SqlText.Contains(query.Text));
        }

        return (string.Join(" AND ", where), parameters);
    }
}
