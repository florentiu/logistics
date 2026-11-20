using Tms.Shared;
using Tms.Shipping;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Shipping.Infrastructure;

/// <summary>
/// Expedierile (shipments) și pașii lor (shipment_events). Un rând cu o stare care nu mai
/// există (date vechi) se lasă deoparte.
/// </summary>
public sealed class DbShipmentRepository(Database database) : IShipmentRepository
{
    public async Task<Shipment?> FindAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.RowAsync("SELECT * FROM shipments WHERE id = @id", new { id }).ConfigureAwait(false);

        return row is null ? null : FromRow(row);
    }

    public async Task<IReadOnlyDictionary<string, Shipment>> ActiveForAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            "SELECT * FROM shipments WHERE order_number = ANY(@numbers) AND status <> @cancelled ORDER BY id",
            new { numbers = orderNumbers.ToArray(), cancelled = ShipmentStatus.Cancelled.Value }).ConfigureAwait(false);

        var found = new OrderedDictionary<string, Shipment>();
        foreach (var shipment in rows.Select(FromRow).OfType<Shipment>())
        {
            found[shipment.OrderNumber] = shipment;
        }

        return found;
    }

    public async Task<Shipment?> FindByAwbAsync(string awb, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.RowAsync("SELECT * FROM shipments WHERE awb = @awb ORDER BY id DESC LIMIT 1", new { awb }).ConfigureAwait(false);

        return row is null ? null : FromRow(row);
    }

    public async Task<IReadOnlyList<Shipment>> InProgressAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            "SELECT * FROM shipments WHERE awb IS NOT NULL AND status <> ALL(@final) ORDER BY id",
            new { final = Enum.GetValues<ShipmentStatus>().Where(s => s.IsFinal).Select(s => s.Value).ToArray() }).ConfigureAwait(false);

        return [.. rows.Select(FromRow).OfType<Shipment>()];
    }

    public async Task<Shipment> SaveAsync(Shipment shipment, CancellationToken cancellationToken = default)
    {
        var row = new
        {
            id = shipment.Id,
            orderNumber = shipment.OrderNumber,
            planDate = shipment.PlanDate,
            carrierId = shipment.CarrierId,
            status = shipment.Status.Value,
            awb = shipment.Awb,
            parcels = shipment.Parcels,
            createdAt = DbValues.Local(shipment.CreatedAt),
            updatedAt = DbValues.Local(shipment.UpdatedAt),
            trackingUrl = shipment.TrackingUrl,
            externalRef = shipment.ExternalRef,
        };
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        if (shipment.Id is { } existing)
        {
            await db.ExecuteAsync(
                """
                UPDATE shipments SET order_number = @orderNumber, plan_date = @planDate, carrier_id = @carrierId, status = @status,
                    awb = @awb, parcels = @parcels, created_at = @createdAt, updated_at = @updatedAt,
                    tracking_url = @trackingUrl, external_ref = @externalRef
                WHERE id = @id
                """,
                row).ConfigureAwait(false);

            return shipment;
        }

        var id = await db.ValueAsync<long>(
            """
            INSERT INTO shipments (order_number, plan_date, carrier_id, status, awb, parcels, created_at, updated_at, tracking_url, external_ref)
            VALUES (@orderNumber, @planDate, @carrierId, @status, @awb, @parcels, @createdAt, @updatedAt, @trackingUrl, @externalRef)
            RETURNING id
            """,
            row).ConfigureAwait(false);

        return shipment with { Id = checked((int)id) };
    }

    public async Task AddEventAsync(int shipmentId, ShipmentEvent shipmentEvent, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO shipment_events (shipment_id, at, status, note, source) VALUES (@shipmentId, @at, @status, @note, @source)",
            new
            {
                shipmentId,
                at = DbValues.Local(shipmentEvent.At),
                status = shipmentEvent.Status.Value,
                note = Texts.Left(shipmentEvent.Note, 255),
                source = shipmentEvent.Source.Value,
            }).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ShipmentEvent>> EventsAsync(int shipmentId, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync("SELECT * FROM shipment_events WHERE shipment_id = @shipmentId ORDER BY id", new { shipmentId }).ConfigureAwait(false);

        List<ShipmentEvent> events = [];
        foreach (var row in rows)
        {
            if (ShipmentStatus.TryFrom(row.GetString("status")) is { } status)
            {
                events.Add(new ShipmentEvent(
                    row.GetTime("at"),
                    status,
                    row.GetString("note"),
                    // sursa doar se ține minte (nu se arată nicăieri): una necunoscută e „manual”
                    ShipmentEventSource.TryFrom(row.GetString("source")) ?? ShipmentEventSource.Manual));
            }
        }

        return events;
    }

    public async Task<IReadOnlyDictionary<ShipmentStatus, int>> CountsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync("SELECT status, COUNT(*) AS n FROM shipments GROUP BY status").ConfigureAwait(false);

        // doar stările cunoscute (în PHP le păstra pe toate, iar ShippingService le arăta doar pe acestea)
        var counts = new Dictionary<ShipmentStatus, int>();
        foreach (var row in rows)
        {
            if (ShipmentStatus.TryFrom(row.GetString("status")) is { } status)
            {
                counts[status] = row.GetInt32("n");
            }
        }

        return counts;
    }

    private static Shipment? FromRow(Row row) =>
        ShipmentStatus.TryFrom(row.GetString("status")) is { } status
            ? new Shipment(
                row.GetInt32("id"),
                row.GetString("order_number"),
                row.GetDay("plan_date"),
                row.GetString("carrier_id"),
                status,
                row.GetStringOrNull("awb"),
                row.GetInt32("parcels"),
                row.GetTime("created_at"),
                row.GetTime("updated_at"),
                row.GetStringOrNull("tracking_url"),
                row.GetStringOrNull("external_ref"))
            : null;
}
