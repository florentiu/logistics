using System.Globalization;
using System.Net;
using Tms.Fleet;
using Tms.Web.Search;

namespace Tms.Web.Modules.Fleet.Infrastructure;

/// <summary>
/// Vehiculele, în căutarea aplicației: după numărul de înmatriculare (fără spații, cratime sau
/// litere mari), șofer sau tip. Numărul care începe cu textul căutat vine primul.
/// </summary>
public sealed class VehicleSearchSource(IFleetRepository fleet) : ISearchSource
{
    private static readonly NumberFormatInfo Romanian = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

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
                Url: $"vehicles?v={WebUtility.UrlEncode(v.Id)}",
                Detail: string.Join(" · ", new[] { v.Type, v.Driver ?? "" }.Where(f => f.Length > 0)),
                // ca number_format(..., 1, ',', '.') din PHP
                Hint: Math.Round((decimal)v.CapacityM3, 1, MidpointRounding.AwayFromZero).ToString("#,0.0", Romanian) + " m³")),
        ];
    }
}
