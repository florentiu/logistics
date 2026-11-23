using System.Net;
using Logistics.Domain.Fleet;
using Logistics.Domain.Shared;
using Logistics.Web.Search;

namespace Logistics.Web.Fleet;

/// <summary>
/// Vehiculele, în căutarea aplicației: după numărul de înmatriculare (fără spații, cratime sau
/// litere mari), șofer sau tip. Numărul care începe cu textul căutat vine primul. Duce la cursa
/// mașinii (Curse, cu mașina aleasă), de unde se ajunge și la încărcarea ei.
/// </summary>
public sealed class VehicleSearchSource(IFleetRepository fleet) : ISearchSource
{
    public string Title => "Vehicule";

    public async Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default)
    {
        var needle = AppSearch.Normalize(query);
        var matches = (await fleet.AllAsync(cancellationToken).ConfigureAwait(false))
            .Where(v => new[] { v.Plate, v.Driver ?? "", v.Type }.Any(field => AppSearch.Normalize(field).Contains(needle, StringComparison.Ordinal)))
            // numărul de înmatriculare care începe cu textul căutat, înaintea celorlalte (stabil, ca usort)
            .OrderByDescending(v => AppSearch.Normalize(v.Plate).StartsWith(needle, StringComparison.Ordinal));

        return
        [
            .. matches.Take(limit).Select(v => new SearchHit(
                Title: v.Plate,
                Url: $"trips?v={WebUtility.UrlEncode(v.Id)}",
                Detail: string.Join(" · ", new[] { v.Type, v.Driver ?? "" }.Where(f => f.Length > 0)),
                Hint: RomanianFormat.Number(v.CapacityM3, 1) + " m³")),
        ];
    }
}
