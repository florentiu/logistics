using Logistics.Domain.Shipping;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Shipping;

/// <summary>
/// Expedierile (shipments) și pașii lor (shipment_events). Un rând cu o stare pe care aplicația
/// n-o cunoaște se lasă deoparte.
/// </summary>
internal sealed class DbShipmentRepository(LogisticsDbContext context) : IShipmentRepository
{
    public async Task<Shipment?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        (await context.Shipments.FirstOrDefaultAsync(shipment => shipment.Id == id, cancellationToken).ConfigureAwait(false))?.ToShipment();

    public async Task<IReadOnlyDictionary<string, Shipment>> ActiveForAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default)
    {
        var numbers = orderNumbers.ToList();
        var cancelled = ShipmentStatus.Cancelled.Value;
        var rows = await context.Shipments
            .Where(shipment => numbers.Contains(shipment.OrderNumber) && shipment.Status != cancelled)
            .OrderBy(shipment => shipment.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var found = new OrderedDictionary<string, Shipment>();
        foreach (var shipment in rows.Select(row => row.ToShipment()).OfType<Shipment>())
        {
            found[shipment.OrderNumber] = shipment;
        }

        return found;
    }

    public async Task<Shipment?> FindByAwbAsync(string awb, CancellationToken cancellationToken = default) =>
        (await context.Shipments
            .Where(shipment => shipment.Awb == awb)
            .OrderByDescending(shipment => shipment.Id)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false))?.ToShipment();

    public async Task<IReadOnlyList<Shipment>> InProgressAsync(CancellationToken cancellationToken = default)
    {
        var final = Enum.GetValues<ShipmentStatus>().Where(status => status.IsFinal).Select(status => status.Value).ToList();
        var rows = await context.Shipments
            .Where(shipment => shipment.Awb != null && !final.Contains(shipment.Status))
            .OrderBy(shipment => shipment.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return [.. rows.Select(row => row.ToShipment()).OfType<Shipment>()];
    }

    public async Task<Shipment> SaveAsync(Shipment shipment, CancellationToken cancellationToken = default)
    {
        if (shipment.Id is not null)
        {
            // doar peste versiunea citită: altfel altcineva a salvat expedierea între timp
            var saved = shipment with { Version = shipment.Version + 1 };
            context.Shipments.Update(ShipmentRow.From(saved)).Property(row => row.Version).OriginalValue = shipment.Version;
            try
            {
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw shipment.ChangedMeanwhile();
            }

            return saved;
        }

        var added = ShipmentRow.From(shipment with { Version = 1 });
        context.Shipments.Add(added);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return shipment with { Id = checked((int)added.Id), Version = 1 };
    }

    public async Task AddEventAsync(int shipmentId, ShipmentEvent shipmentEvent, CancellationToken cancellationToken = default)
    {
        context.ShipmentEvents.Add(ShipmentEventRow.From(shipmentId, shipmentEvent));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ShipmentEvent>> EventsAsync(int shipmentId, CancellationToken cancellationToken = default) =>
        [.. (await context.ShipmentEvents.Where(step => step.ShipmentId == shipmentId).OrderBy(step => step.Id).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(row => row.ToEvent())
            .OfType<ShipmentEvent>()];

    public async Task<IReadOnlyDictionary<ShipmentStatus, int>> CountsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await context.Shipments
            .GroupBy(shipment => shipment.Status)
            .Select(statuses => new { Status = statuses.Key, Count = statuses.Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        // doar stările cunoscute
        var counts = new Dictionary<ShipmentStatus, int>();
        foreach (var row in rows)
        {
            if (ShipmentStatus.TryFrom(row.Status) is { } status)
            {
                counts[status] = row.Count;
            }
        }

        return counts;
    }
}
