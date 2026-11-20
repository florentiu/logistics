using System.Globalization;
using System.Net;
using Tms.Inbound;
using Tms.Web.Infrastructure;
using Tms.Web.Search;

namespace Tms.Web.Modules.Inbound.Infrastructure;

/// <summary>
/// Sosirile, în căutarea aplicației: după numărul avizului, furnizor sau numărul auto (cu sau
/// fără spații). Avizul scris întreg vine primul, apoi cele mai noi. Rezultatul deschide lista
/// Sosiri în ziua sosirii, filtrată pe aviz.
/// </summary>
public sealed class ArrivalSearchSource(Database database) : ISearchSource
{
    public string Title => "Sosiri";

    public async Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            """
            SELECT number, supplier, plate, expected_at, status FROM arrivals
            WHERE number::text ILIKE @pattern OR supplier::text ILIKE @pattern
               OR REPLACE(REPLACE(COALESCE(plate, ''), ' ', ''), '-', '') ILIKE @plate
            ORDER BY CASE WHEN LOWER(number) = LOWER(@query) THEN 0 ELSE 1 END, expected_at DESC
            LIMIT @limit
            """,
            new
            {
                query,
                limit,
                pattern = $"%{query}%",
                plate = $"%{query.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal)}%",
            }).ConfigureAwait(false);

        return
        [
            .. rows.Select(row =>
            {
                var at = row.GetDateTime("expected_at");
                var number = row.GetString("number");

                return new SearchHit(
                    Title: number,
                    // ca http_build_query din PHP
                    Url: $"inbound?date={at.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}&q={WebUtility.UrlEncode(number)}",
                    Detail: string.Join(" · ", new[] { row.GetString("supplier"), row.GetStringOrNull("plate") ?? "" }.Where(p => p.Length > 0)),
                    Hint: at.ToString("dd.MM, HH:mm", CultureInfo.InvariantCulture) + " · " + (ArrivalStatus.TryFrom(row.GetString("status"))?.Title ?? ""));
            }),
        ];
    }
}
