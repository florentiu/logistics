using System.Globalization;
using Logistics.Platform.Search;
using Microsoft.AspNetCore.Http;

namespace Logistics.Orders.Infrastructure;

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
        var rows = await orders.FindAsync(
            filter,
            "CASE WHEN LOWER(number) = LOWER(@exact) THEN 0 ELSE 1 END, received_at DESC, id DESC",
            limit,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        return
        [
            .. rows.Select(order => new SearchHit(
                Title: order.Number,
                Url: "orders" + QueryString.Create(new Dictionary<string, string?> { ["date"] = order.ReceivedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["q"] = order.Number }),
                Detail: $"{order.Client} · {order.City}, {order.County}",
                Hint: order.ReceivedAt.ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture))),
        ];
    }
}
