using System.Globalization;
using System.Net;
using Tms.Web.Search;

namespace Tms.Web.Modules.Orders.Infrastructure;

/// <summary>
/// Comenzile, în căutarea aplicației: după număr, client sau localitate, din orice zi. Numărul
/// scris întreg vine primul, apoi cele mai noi. Rezultatul deschide pagina Comenzi în ziua
/// comenzii, filtrată pe ea.
/// </summary>
public sealed class OrderSearchSource(OrderSearch orders) : ISearchSource
{
    public string Title => "Comenzi";

    public async Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default)
    {
        var filter = OrderSearch.Filter(null, query, null);
        filter.Parameters.Add("exact", query);
        var rows = await orders.RowsAsync(
            filter,
            "CASE WHEN LOWER(number) = LOWER(@exact) THEN 0 ELSE 1 END, received_at DESC, id DESC",
            limit,
            "number, received_at, client, city, county",
            cancellationToken: cancellationToken).ConfigureAwait(false);

        return
        [
            .. rows.Select(row =>
            {
                var received = row.GetDateTime("received_at");
                var number = row.GetString("number");
                var day = received.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

                return new SearchHit(
                    Title: number,
                    // ca http_build_query din PHP
                    Url: $"orders?date={WebUtility.UrlEncode(day)}&q={WebUtility.UrlEncode(number)}",
                    Detail: $"{row.GetString("client")} · {row.GetString("city")}, {row.GetString("county")}",
                    Hint: received.ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture));
            }),
        ];
    }
}
