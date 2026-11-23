using Logistics.Domain.Inbound;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Inbound;

/// <summary>Sosirile pentru căutarea aplicației (<see cref="IArrivalSearch"/>), pe tabela arrivals.</summary>
internal sealed class ArrivalSearch(Database database) : IArrivalSearch
{
    public async Task<IReadOnlyList<ArrivalSummary>> FindAsync(string text, int limit, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.QueryAsync<ArrivalSummary>(
            """
            SELECT number, supplier, plate, expected_at, status FROM arrivals
            WHERE number ILIKE @pattern OR supplier ILIKE @pattern
               OR REPLACE(REPLACE(COALESCE(plate, ''), ' ', ''), '-', '') ILIKE @plate
            ORDER BY CASE WHEN LOWER(number) = LOWER(@query) THEN 0 ELSE 1 END, expected_at DESC
            LIMIT @limit
            """,
            new
            {
                query = text,
                limit,
                pattern = SqlText.Contains(text),
                plate = SqlText.Contains(text.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal)),
            }).ConfigureAwait(false);
    }
}
