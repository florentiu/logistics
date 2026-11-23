using System.Globalization;
using Logistics.Inbound.Domain;
using Logistics.Platform.Search;
using Microsoft.AspNetCore.Http;

namespace Logistics.Inbound.Search;

/// <summary>
/// Sosirile, în căutarea aplicației: după numărul avizului, furnizor sau numărul auto (cu sau
/// fără spații). Avizul scris întreg vine primul, apoi cele mai noi. Rezultatul deschide lista
/// Sosiri în ziua sosirii, filtrată pe aviz.
/// </summary>
public sealed class ArrivalSearchSource(IArrivalSearch arrivals) : ISearchSource
{
    public string Title => "Sosiri";

    public async Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default) =>
    [
        .. (await arrivals.FindAsync(query, limit, cancellationToken).ConfigureAwait(false)).Select(row => new SearchHit(
            Title: row.Number,
            Url: "inbound" + QueryString.Create(new Dictionary<string, string?> { ["date"] = row.ExpectedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["q"] = row.Number }),
            Detail: string.Join(" · ", new[] { row.Supplier, row.Plate ?? "" }.Where(p => p.Length > 0)),
            Hint: row.ExpectedAt.ToString("dd.MM, HH:mm", CultureInfo.InvariantCulture) + " · " + (ArrivalStatus.TryFrom(row.Status)?.Title ?? ""))),
    ];
}
