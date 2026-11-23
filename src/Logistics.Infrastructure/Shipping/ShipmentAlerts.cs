using Logistics.Domain.Shipping;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Shipping;

/// <summary>Ce se numără la expedieri pentru „De rezolvat” (<see cref="IShipmentAlerts"/>), pe tabelele shipments și shipment_events.</summary>
internal sealed class ShipmentAlerts(Database database) : IShipmentAlerts
{
    public async Task<int> UnansweredAsync(DateTimeOffset askedBefore, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.ValueAsync<int>(
            "SELECT count(*)::int FROM shipments WHERE carrier_request IS NOT NULL AND (carrier_request_unknown OR carrier_request_at < @askedBefore)",
            new { askedBefore }).ConfigureAwait(false);
    }

    public async Task<int> CountAsync(
        IReadOnlyCollection<ShipmentStatus> statuses,
        DateTimeOffset? updatedBefore = null,
        DateTimeOffset? updatedSince = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.ValueAsync<int>(
            "SELECT count(*)::int FROM shipments WHERE status = ANY(@statuses)"
                + (updatedBefore is null ? "" : " AND updated_at < @updatedBefore")
                + (updatedSince is null ? "" : " AND updated_at >= @updatedSince"),
            new { statuses = statuses.Select(s => s.Value).ToArray(), updatedBefore, updatedSince }).ConfigureAwait(false);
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
}
