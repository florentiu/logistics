using System.Globalization;
using Logistics.Inbound.Domain;
using Logistics.Platform.Data;
using Logistics.Platform.Modules;
using Logistics.Platform.Search;
using Microsoft.AspNetCore.Http;

namespace Logistics.Inbound.Infrastructure;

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
        var rows = await db.QueryAsync<Hit>(
            """
            SELECT number, supplier, plate, expected_at, status FROM arrivals
            WHERE number ILIKE @pattern OR supplier ILIKE @pattern
               OR REPLACE(REPLACE(COALESCE(plate, ''), ' ', ''), '-', '') ILIKE @plate
            ORDER BY CASE WHEN LOWER(number) = LOWER(@query) THEN 0 ELSE 1 END, expected_at DESC
            LIMIT @limit
            """,
            new
            {
                query,
                limit,
                pattern = SqlText.Contains(query),
                plate = SqlText.Contains(query.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal)),
            }).ConfigureAwait(false);

        return
        [
            .. rows.Select(row => new SearchHit(
                Title: row.Number,
                Url: "inbound" + QueryString.Create(new Dictionary<string, string?> { ["date"] = row.ExpectedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["q"] = row.Number }),
                Detail: string.Join(" · ", new[] { row.Supplier, row.Plate ?? "" }.Where(p => p.Length > 0)),
                Hint: row.ExpectedAt.ToString("dd.MM, HH:mm", CultureInfo.InvariantCulture) + " · " + (ArrivalStatus.TryFrom(row.Status)?.Title ?? ""))),
        ];
    }

    private sealed record Hit
    {
        public required string Number { get; init; }

        public required string Supplier { get; init; }

        public string? Plate { get; init; }

        public DateTimeOffset ExpectedAt { get; init; }

        public required string Status { get; init; }
    }
}
