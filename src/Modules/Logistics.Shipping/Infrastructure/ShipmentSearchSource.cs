using Logistics.Platform.Modules;
using Logistics.Platform.Search;
using Logistics.Shipping.Domain;
using Microsoft.AspNetCore.Http;

namespace Logistics.Shipping.Infrastructure;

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
        .. (await shipments.FindAsync(ShipmentSearch.Filter(null, query, null), limit, cancellationToken: cancellationToken).ConfigureAwait(false)).Select(row =>
        {
            var awb = row.Awb ?? "";
            var code = awb.Length > 0 ? awb : row.OrderNumber;

            return new SearchHit(
                Title: code,
                Url: "shipments" + QueryString.Create("q", code),
                Detail: string.Join(" · ", new[] { awb.Length > 0 ? row.OrderNumber : "", row.Client ?? "", row.City ?? "" }.Where(p => p.Length > 0)),
                Hint: ShipmentStatus.TryFrom(row.Status)?.Title ?? "");
        }),
    ];
}
