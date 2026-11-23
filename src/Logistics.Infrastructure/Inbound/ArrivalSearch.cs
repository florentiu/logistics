using Logistics.Domain.Inbound;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Inbound;

/// <summary>
/// Sosirile pentru căutarea aplicației (<see cref="IArrivalSearch"/>): după aviz, furnizor sau
/// numărul auto (fără spații și cratime), fără să conteze literele mari.
/// </summary>
internal sealed class ArrivalSearch(LogisticsDbContext context) : IArrivalSearch
{
    public async Task<IReadOnlyList<ArrivalSummary>> FindAsync(string text, int limit, CancellationToken cancellationToken = default)
    {
        var plate = text.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);

        return await context.Arrivals
            .Where(TextSearch.AnyContains<ArrivalRow>(text, arrival => arrival.Number, arrival => arrival.Supplier)
                // numărul auto, fără spații și cratime
                .Or(TextSearch.AnyContains<ArrivalRow>(plate, arrival => arrival.Plate == null ? null : arrival.Plate.Replace(" ", "").Replace("-", ""))))
            // avizul căutat chiar așa, întâi
            .OrderBy(TextSearch.ExactFirst<ArrivalRow>(text, arrival => arrival.Number))
            .ThenByDescending(arrival => arrival.ExpectedAt)
            .Take(limit)
            .Select(arrival => new ArrivalSummary
            {
                Number = arrival.Number,
                Supplier = arrival.Supplier,
                Plate = arrival.Plate,
                ExpectedAt = arrival.ExpectedAt,
                Status = arrival.Status,
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }
}
