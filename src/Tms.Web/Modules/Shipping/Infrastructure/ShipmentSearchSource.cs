using System.Net;
using Tms.Shipping;
using Tms.Web.Search;

namespace Tms.Web.Modules.Shipping.Infrastructure;

/// <summary>
/// Expedierile, în căutarea aplicației: după AWB, comandă sau client, cele mai recente întâi.
/// Rezultatul deschide pagina Expedieri filtrată pe AWB (sau pe comandă, cât timp expedierea nu
/// are AWB).
/// </summary>
public sealed class ShipmentSearchSource(ShipmentSearch shipments) : ISearchSource
{
    public string Title => "Expedieri";

    public async Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default) =>
    [
        .. (await shipments.RowsAsync(ShipmentSearch.Filter(null, query, null), limit, cancellationToken: cancellationToken).ConfigureAwait(false)).Select(row =>
        {
            var awb = row.GetStringOrNull("awb") ?? "";
            var code = awb.Length > 0 ? awb : row.GetString("order_number");

            return new SearchHit(
                Title: code,
                Url: $"shipments?q={WebUtility.UrlEncode(code)}",
                Detail: string.Join(" · ", new[] { awb.Length > 0 ? row.GetString("order_number") : "", row.GetStringOrNull("client") ?? "", row.GetStringOrNull("city") ?? "" }.Where(p => p.Length > 0)),
                Hint: ShipmentStatus.TryFrom(row.GetString("status"))?.Title ?? "");
        }),
    ];
}
