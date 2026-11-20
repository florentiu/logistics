using System.Globalization;
using Dapper;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Shipping.Infrastructure;

/// <summary>Filtrul expedierilor: condiția SQL și parametrii ei.</summary>
public sealed record ShipmentFilter(string Where, DynamicParameters Parameters);

/// <summary>Lista expedierilor (pagina Expedieri, Ctrl K): cu clientul și localitatea comenzii, după filtre.</summary>
public sealed class ShipmentSearch(Database database)
{
    private const string From = "FROM shipments LEFT JOIN orders ON orders.number = shipments.order_number";

    /// <summary>
    /// O stare (sau null = toate), o parte din comandă, AWB sau client (fără să conteze literele
    /// mari) și transportatorul.
    /// </summary>
    /// <remarks>Un text gol sau „0” nu filtrează, ca în PHP (unde „0” e fals).</remarks>
    public static ShipmentFilter Filter(string? status, string? search, string? carrier)
    {
        List<string> where = ["TRUE"];
        var parameters = new DynamicParameters();
        if (Given(status))
        {
            where.Add("shipments.status = @status");
            parameters.Add("status", status);
        }
        if (Given(carrier))
        {
            where.Add("shipments.carrier_id = @carrier");
            parameters.Add("carrier", carrier);
        }
        if (Given(search))
        {
            // ILIKE, ca whereLike din Laravel; % și _ caută ca în PHP
            where.Add("(shipments.order_number::text ILIKE @pattern OR shipments.awb::text ILIKE @pattern OR orders.client::text ILIKE @pattern)");
            parameters.Add("pattern", $"%{search}%");
        }

        return new ShipmentFilter(string.Join(" AND ", where), parameters);
    }

    /// <summary>Expedierile filtrate, cele mai recente întâi: cel mult <paramref name="limit"/>, de la <paramref name="offset"/> (o pagină).</summary>
    public async Task<IReadOnlyList<Row>> RowsAsync(ShipmentFilter filter, int? limit = null, long offset = 0, CancellationToken cancellationToken = default)
    {
        var top = limit is { } n ? string.Create(CultureInfo.InvariantCulture, $" LIMIT {n}") : "";
        var skip = offset > 0 ? string.Create(CultureInfo.InvariantCulture, $" OFFSET {offset}") : "";
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.RowsAsync(
            $"SELECT shipments.*, orders.client, orders.city, orders.county {From} WHERE {filter.Where} ORDER BY shipments.updated_at DESC, shipments.id DESC{top}{skip}",
            filter.Parameters).ConfigureAwait(false);
    }

    /// <summary>Câte expedieri trec de filtru, pe toate paginile.</summary>
    public async Task<int> CountAsync(ShipmentFilter filter, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return (await db.RowAsync($"SELECT COUNT(*) AS n {From} WHERE {filter.Where}", filter.Parameters).ConfigureAwait(false))!.GetInt32("n");
    }

    private static bool Given(string? value) => !string.IsNullOrEmpty(value) && value != "0";
}
