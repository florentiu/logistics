using System.Globalization;
using Dapper;
using Logistics.Web.Infrastructure;

namespace Logistics.Web.Modules.Shipping.Infrastructure;

/// <summary>Filtrul expedierilor: condiția SQL și parametrii ei.</summary>
public sealed record ShipmentFilter(string Where, DynamicParameters Parameters);

/// <summary>Lista expedierilor (pagina Expedieri, Ctrl K): cu clientul și localitatea comenzii, după filtre.</summary>
public sealed class ShipmentSearch(Database database)
{
    private const string From = "FROM shipments LEFT JOIN orders ON orders.number = shipments.order_number";

    /// <summary>
    /// O stare (sau null = toate), o parte din comandă, AWB sau client (fără să conteze literele
    /// mari) și transportatorul. Un text gol nu filtrează.
    /// </summary>
    public static ShipmentFilter Filter(string? status, string? search, string? carrier)
    {
        List<string> where = ["TRUE"];
        var parameters = new DynamicParameters();
        if (!string.IsNullOrEmpty(status))
        {
            where.Add("shipments.status = @status");
            parameters.Add("status", status);
        }
        if (!string.IsNullOrEmpty(carrier))
        {
            where.Add("shipments.carrier_id = @carrier");
            parameters.Add("carrier", carrier);
        }
        if (!string.IsNullOrEmpty(search))
        {
            where.Add("(shipments.order_number ILIKE @pattern OR shipments.awb ILIKE @pattern OR orders.client ILIKE @pattern)");
            parameters.Add("pattern", SqlText.Contains(search));
        }

        return new ShipmentFilter(string.Join(" AND ", where), parameters);
    }

    /// <summary>Expedierile filtrate, cele mai recente întâi: cel mult <paramref name="limit"/>, de la <paramref name="offset"/> (o pagină).</summary>
    public async Task<IReadOnlyList<ShipmentRecord>> FindAsync(ShipmentFilter filter, int? limit = null, long offset = 0, CancellationToken cancellationToken = default)
    {
        var top = limit is { } n ? string.Create(CultureInfo.InvariantCulture, $" LIMIT {n}") : "";
        var skip = offset > 0 ? string.Create(CultureInfo.InvariantCulture, $" OFFSET {offset}") : "";
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.QueryAsync<ShipmentRecord>(
            $"SELECT shipments.*, orders.client, orders.city, orders.county {From} WHERE {filter.Where} ORDER BY shipments.updated_at DESC, shipments.id DESC{top}{skip}",
            filter.Parameters).ConfigureAwait(false);
    }

    /// <summary>Câte expedieri trec de filtru, pe toate paginile.</summary>
    public async Task<int> CountAsync(ShipmentFilter filter, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.ValueAsync<int>($"SELECT COUNT(*)::int {From} WHERE {filter.Where}", filter.Parameters).ConfigureAwait(false);
    }
}
