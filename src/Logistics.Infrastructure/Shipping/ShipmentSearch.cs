using Logistics.Domain.Shipping;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Shipping;

/// <summary>Lista expedierilor (<see cref="IShipmentSearch"/>), cu clientul și localitatea comenzii, dacă mai există comanda.</summary>
internal sealed class ShipmentSearch(LogisticsDbContext context) : IShipmentSearch
{
    public async Task<IReadOnlyList<ShipmentRecord>> FindAsync(ShipmentQuery query, int? limit = null, long offset = 0, CancellationToken cancellationToken = default)
    {
        var page = Matching(query).OrderByDescending(row => row.Shipment.UpdatedAt).ThenByDescending(row => row.Shipment.Id).Skip(checked((int)offset));
        var found = await (limit is { } count ? page.Take(count) : page).ToListAsync(cancellationToken).ConfigureAwait(false);

        return [.. found.Select(row => row.Shipment.ToRecord(row.Client, row.City, row.County))];
    }

    public Task<int> CountAsync(ShipmentQuery query, CancellationToken cancellationToken = default) =>
        Matching(query).CountAsync(cancellationToken);

    // o condiție lipsă sau goală nu filtrează
    private IQueryable<Found> Matching(ShipmentQuery query)
    {
        var found =
            from shipment in context.Shipments
            join order in context.Orders on shipment.OrderNumber equals order.Number into orders
            from order in orders.DefaultIfEmpty()
            select new Found { Shipment = shipment, Client = order.Client, City = order.City, County = order.County };
        if (query.Status is { } status)
        {
            var value = status.Value;
            found = found.Where(row => row.Shipment.Status == value);
        }
        if (!string.IsNullOrEmpty(query.Carrier))
        {
            var carrier = query.Carrier;
            found = found.Where(row => row.Shipment.CarrierId == carrier);
        }
        if (!string.IsNullOrEmpty(query.Text))
        {
            found = found.Where(TextSearch.AnyContains<Found>(query.Text, row => row.Shipment.OrderNumber, row => row.Shipment.Awb, row => row.Client));
        }

        return found;
    }

    /// <summary>O expediere găsită, cu clientul și localitatea comenzii ei (null dacă nu mai e comanda).</summary>
    private sealed class Found
    {
        public required ShipmentRow Shipment { get; init; }

        public string? Client { get; init; }

        public string? City { get; init; }

        public string? County { get; init; }
    }
}
