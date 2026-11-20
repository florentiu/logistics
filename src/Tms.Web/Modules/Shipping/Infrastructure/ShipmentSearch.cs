using Dapper;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Shipping.Infrastructure;

/// <summary>Lista expedierilor (pagina Expedieri, Ctrl K): cu clientul și localitatea comenzii, după filtre.</summary>
public sealed class ShipmentSearch(Database database)
{
    /// <summary>
    /// O stare (sau null = toate), o parte din comandă, AWB sau client (fără să conteze literele
    /// mari) și transportatorul; cele mai recente întâi.
    /// </summary>
    public async Task<IReadOnlyList<Row>> RowsAsync(string? status, string? search, string? carrier, int? limit = null, CancellationToken cancellationToken = default)
    {
        List<string> where = ["TRUE"];
        var parameters = new DynamicParameters();
        if (!string.IsNullOrEmpty(status) && status != "0")
        {
            where.Add("shipments.status = @status");
            parameters.Add("status", status);
        }
        if (!string.IsNullOrEmpty(carrier) && carrier != "0")
        {
            where.Add("shipments.carrier_id = @carrier");
            parameters.Add("carrier", carrier);
        }
        if (!string.IsNullOrEmpty(search) && search != "0")
        {
            // ILIKE, ca whereLike din Laravel; % și _ caută ca în PHP
            where.Add("(shipments.order_number::text ILIKE @pattern OR shipments.awb::text ILIKE @pattern OR orders.client::text ILIKE @pattern)");
            parameters.Add("pattern", $"%{search}%");
        }
        var top = limit is { } n ? $" LIMIT {n}" : "";

        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.RowsAsync(
            $"""
            SELECT shipments.*, orders.client, orders.city, orders.county FROM shipments
            LEFT JOIN orders ON orders.number = shipments.order_number
            WHERE {string.Join(" AND ", where)}
            ORDER BY shipments.updated_at DESC, shipments.id DESC{top}
            """,
            parameters).ConfigureAwait(false);
    }
}
