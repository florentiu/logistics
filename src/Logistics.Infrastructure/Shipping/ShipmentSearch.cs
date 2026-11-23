using System.Globalization;
using Dapper;
using Logistics.Domain.Shipping;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Shipping;

/// <summary>Ce se citește despre expedieri (<see cref="IShipmentSearch"/>), pe tabelele shipments și orders.</summary>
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

    public async Task<int> UnansweredAsync(DateTimeOffset askedBefore, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.ValueAsync<int>(
            "SELECT count(*)::int FROM shipments WHERE carrier_request IS NOT NULL AND (carrier_request_unknown OR carrier_request_at < @askedBefore)",
            new { askedBefore }).ConfigureAwait(false);
    }

    public async Task<(string Note, string OrderNumber)?> LastIssueAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.FirstOrDefaultAsync<(string Note, string OrderNumber)?>(
            """
            SELECT shipment_events.note, shipments.order_number FROM shipment_events
            JOIN shipments ON shipments.id = shipment_events.shipment_id
            WHERE shipments.status = @issue AND shipment_events.status = @issue AND shipment_events.note <> ''
            ORDER BY shipment_events.at DESC LIMIT 1
            """,
            new { issue = ShipmentStatus.Issue.Value }).ConfigureAwait(false);
    }

    public async Task<(int Count, DateOnly? Oldest)> ReadyBeforeAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.FirstOrDefaultAsync<(int Count, DateOnly? Oldest)>(
            "SELECT count(*)::int, min(plan_date) FROM shipments WHERE status = @ready AND plan_date < @day",
            new { ready = ShipmentStatus.Ready.Value, day }).ConfigureAwait(false);
    }

    // condiția SQL și parametrii ei; o condiție lipsă sau goală nu filtrează
    private static (string Where, DynamicParameters Parameters) Where(ShipmentQuery query)
    {
        List<string> where = ["TRUE"];
        var parameters = new DynamicParameters();
        if (query.Statuses is { } statuses)
        {
            where.Add("shipments.status = ANY(@statuses)");
            parameters.Add("statuses", statuses.Select(s => s.Value).ToArray());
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
        if (query.UpdatedBefore is { } before)
        {
            where.Add("shipments.updated_at < @before");
            parameters.Add("before", before);
        }
        if (query.UpdatedSince is { } since)
        {
            where.Add("shipments.updated_at >= @since");
            parameters.Add("since", since);
        }

        return (string.Join(" AND ", where), parameters);
    }
}
