using Logistics.Domain.Shipping;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Shipping;

/// <summary>Ce se numără la expedieri pentru „De rezolvat” (<see cref="IShipmentAlerts"/>), pe expedieri și pașii lor.</summary>
internal sealed class ShipmentAlerts(LogisticsDbContext context) : IShipmentAlerts
{
    public Task<int> UnansweredAsync(DateTimeOffset askedBefore, CancellationToken cancellationToken = default) =>
        context.Shipments.CountAsync(
            shipment => shipment.CarrierRequest != null && (shipment.CarrierRequestUnknown || shipment.CarrierRequestAt < askedBefore),
            cancellationToken);

    public Task<int> CountAsync(
        IReadOnlyCollection<ShipmentStatus> statuses,
        DateTimeOffset? updatedBefore = null,
        DateTimeOffset? updatedSince = null,
        CancellationToken cancellationToken = default)
    {
        var values = statuses.Select(status => status.Value).ToList();
        var shipments = context.Shipments.Where(shipment => values.Contains(shipment.Status));
        if (updatedBefore is { } before)
        {
            shipments = shipments.Where(shipment => shipment.UpdatedAt < before);
        }
        if (updatedSince is { } since)
        {
            shipments = shipments.Where(shipment => shipment.UpdatedAt >= since);
        }

        return shipments.CountAsync(cancellationToken);
    }

    public async Task<(string Note, string OrderNumber)?> LastIssueAsync(CancellationToken cancellationToken = default)
    {
        var issue = ShipmentStatus.Issue.Value;
        var last = await (
            from step in context.ShipmentEvents
            join shipment in context.Shipments on step.ShipmentId equals shipment.Id
            where shipment.Status == issue && step.Status == issue && step.Note != ""
            orderby step.At descending
            select new { step.Note, shipment.OrderNumber })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return last is null ? null : (last.Note, last.OrderNumber);
    }

    public async Task<(int Count, DateOnly? Oldest)> ReadyBeforeAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        var ready = ShipmentStatus.Ready.Value;
        var waiting = await context.Shipments
            .Where(shipment => shipment.Status == ready && shipment.PlanDate < day)
            .GroupBy(_ => 1)
            .Select(all => new { Count = all.Count(), Oldest = all.Min(shipment => (DateOnly?)shipment.PlanDate) })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return waiting is null ? (0, null) : (waiting.Count, waiting.Oldest);
    }
}
