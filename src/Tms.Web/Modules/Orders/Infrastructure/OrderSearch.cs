using System.Globalization;
using System.Text.Json.Nodes;
using Dapper;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Orders.Infrastructure;

/// <summary>Filtrul comenzilor: condiția SQL și parametrii ei.</summary>
public sealed record OrderFilter(string Where, DynamicParameters Parameters);

/// <summary>Comenzile filtrate, pe toate paginile: câte sunt, câte colete au și ce volum (m³).</summary>
public sealed record OrderTotals(int Orders, double Parcels, double VolumeM3);

/// <summary>Căutarea din pagina Comenzi (și din Ctrl K) și forma comenzilor în <c>/api/orders</c>.</summary>
public sealed class OrderSearch(Database database)
{
    /// <summary>
    /// Ziua primirii (<paramref name="date"/>, în ora României), textul căutat în număr, client și
    /// localitate (fără să conteze literele mari), zona, și doar anumite numere (de exemplu după
    /// transport). Un text gol nu filtrează.
    /// </summary>
    public static OrderFilter Filter(DateOnly? date, string? search, string? zone, IReadOnlyCollection<string>? numbers = null)
    {
        List<string> where = [];
        var parameters = new DynamicParameters();
        if (date is { } day)
        {
            var (start, end) = RomanianClock.Day(day);
            where.Add("received_at >= @start AND received_at < @end");
            parameters.Add("start", start);
            parameters.Add("end", end);
        }
        if (!string.IsNullOrEmpty(search))
        {
            where.Add("(number ILIKE @pattern OR client ILIKE @pattern OR city ILIKE @pattern)");
            parameters.Add("pattern", SqlText.Contains(search));
        }
        if (!string.IsNullOrEmpty(zone))
        {
            where.Add("zone = @zone");
            parameters.Add("zone", zone);
        }
        if (numbers is not null)
        {
            where.Add("number = ANY(@numbers)");
            parameters.Add("numbers", numbers.ToArray());
        }

        return new OrderFilter(where.Count > 0 ? string.Join(" AND ", where) : "TRUE", parameters);
    }

    /// <summary>Comenzile filtrate, în ordinea dată, cel mult <paramref name="limit"/>, de la <paramref name="offset"/> (o pagină).</summary>
    public async Task<IReadOnlyList<OrderRecord>> FindAsync(OrderFilter filter, string orderBy, int? limit = null, long offset = 0, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var top = limit is { } n ? string.Create(CultureInfo.InvariantCulture, $" LIMIT {n}") : "";
        var skip = offset > 0 ? string.Create(CultureInfo.InvariantCulture, $" OFFSET {offset}") : "";

        return await db.QueryAsync<OrderRecord>($"SELECT * FROM orders WHERE {filter.Where} ORDER BY {orderBy}{top}{skip}", filter.Parameters).ConfigureAwait(false);
    }

    /// <summary>Câte comenzi sunt, cu câte colete și ce volum, pe toate paginile.</summary>
    public async Task<OrderTotals> TotalsAsync(OrderFilter filter, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        // pe constructorul lui OrderTotals: coloanele cu numele parametrilor
        return (await db.FirstOrDefaultAsync<OrderTotals>(
            $"SELECT COUNT(*)::int AS orders, COALESCE(SUM(parcels), 0)::float8 AS parcels, COALESCE(SUM(volume_m3), 0) AS volumem3 FROM orders WHERE {filter.Where}",
            filter.Parameters).ConfigureAwait(false))!;
    }

    /// <summary>Pentru API: pachetele ca listă, numerele ca numere, ora ca text.</summary>
    public static JsonObject Present(OrderRecord order) => new()
    {
        ["number"] = order.Number,
        ["received_at"] = order.ReceivedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        ["client"] = order.Client,
        ["city"] = order.City,
        ["county"] = order.County,
        ["zone"] = order.Zone,
        ["lat"] = order.Lat,
        ["lng"] = order.Lng,
        ["parcels"] = order.Parcels,
        ["weight_kg"] = order.WeightKg,
        ["volume_m3"] = order.VolumeM3,
        ["packages"] = JsonNode.Parse(order.Packages),
    };
}
