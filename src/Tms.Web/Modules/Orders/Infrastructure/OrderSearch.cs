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
    /// Ziua primirii (<paramref name="date"/>), textul căutat în număr, client și localitate
    /// (fără să conteze literele mari), zona, și doar anumite numere (de exemplu după transport).
    /// </summary>
    /// <remarks>Un text gol sau „0” nu filtrează, ca în PHP (unde „0” e fals).</remarks>
    public static OrderFilter Filter(DateOnly? date, string? search, string? zone, IReadOnlyCollection<string>? numbers = null)
    {
        List<string> where = [];
        var parameters = new DynamicParameters();
        if (date is { } day)
        {
            var (start, end) = DbValues.WholeDay(day);
            where.Add("received_at >= @start AND received_at <= @end");
            parameters.Add("start", start);
            parameters.Add("end", end);
        }
        if (Given(search))
        {
            // ILIKE în PostgreSQL, ca whereLike din Laravel; textul nu e escapat: % și _ caută ca în PHP
            where.Add("(number::text ILIKE @pattern OR client::text ILIKE @pattern OR city::text ILIKE @pattern)");
            parameters.Add("pattern", $"%{search}%");
        }
        if (Given(zone))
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

    /// <summary>Rândurile filtrate, în ordinea dată, cel mult <paramref name="limit"/>, de la <paramref name="offset"/> (o pagină).</summary>
    public async Task<IReadOnlyList<Row>> RowsAsync(OrderFilter filter, string orderBy, int? limit = null, string columns = "*", long offset = 0, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var top = limit is { } n ? string.Create(CultureInfo.InvariantCulture, $" LIMIT {n}") : "";
        var skip = offset > 0 ? string.Create(CultureInfo.InvariantCulture, $" OFFSET {offset}") : "";

        return await db.RowsAsync($"SELECT {columns} FROM orders WHERE {filter.Where} ORDER BY {orderBy}{top}{skip}", filter.Parameters).ConfigureAwait(false);
    }

    /// <summary>Câte comenzi sunt, cu câte colete și ce volum, pe toate paginile.</summary>
    public async Task<OrderTotals> TotalsAsync(OrderFilter filter, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = (await db.RowAsync(
            $"SELECT COUNT(*) AS orders, COALESCE(SUM(volume_m3), 0) AS m3, COALESCE(SUM(parcels), 0) AS parcels FROM orders WHERE {filter.Where}",
            filter.Parameters).ConfigureAwait(false))!;

        return new OrderTotals(row.GetInt32("orders"), row.GetDouble("parcels"), row.GetDouble("m3"));
    }

    /// <summary>Pentru API: pachetele citite din JSON, numerele ca numere, ora ca text.</summary>
    public static JsonObject Present(Row row) => new()
    {
        ["number"] = row.GetString("number"),
        ["received_at"] = row.GetDateTime("received_at").ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        ["client"] = row.GetString("client"),
        ["city"] = row.GetString("city"),
        ["county"] = row.GetString("county"),
        ["zone"] = row.GetString("zone"),
        ["lat"] = row.GetDouble("lat"),
        ["lng"] = row.GetDouble("lng"),
        ["parcels"] = row.GetInt32("parcels"),
        ["weight_kg"] = row.GetDouble("weight_kg"),
        ["volume_m3"] = row.GetDouble("volume_m3"),
        ["packages"] = row.GetJsonOrNull("packages") is { } packages ? JsonNode.Parse(packages.GetRawText()) : null,
    };

    private static bool Given(string? value) => !string.IsNullOrEmpty(value) && value != "0";
}
