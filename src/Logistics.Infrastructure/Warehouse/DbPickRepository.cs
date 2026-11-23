using Logistics.Domain.Warehouse;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>
/// Listele de culegere (picks) și rândurile lor (pick_lines). Fiecare salvare crește versiunea
/// listei (<see cref="PickRow.Version"/>); una peste o versiune veche e refuzată. O listă cu o
/// stare pe care aplicația n-o cunoaște se lasă deoparte.
/// </summary>
internal sealed class DbPickRepository(LogisticsDbContext context) : IPickRepository
{
    private IQueryable<PickRow> Picks => context.Picks.Include(pick => pick.Lines);

    public async Task<Pick?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        (await PicksAsync(Picks.Where(pick => pick.Id == id), cancellationToken).ConfigureAwait(false)) is [var found, ..] ? found : null;

    public async Task<Pick?> ForOrderAsync(string orderNumber, CancellationToken cancellationToken = default) =>
        (await PicksAsync(Picks.Where(pick => pick.OrderNumber == orderNumber), cancellationToken).ConfigureAwait(false)) is [var first, ..] ? first : null;

    public async Task<IReadOnlyDictionary<string, Pick>> ForOrdersAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default)
    {
        var numbers = orderNumbers.Distinct().ToList();
        var found = new OrderedDictionary<string, Pick>();
        foreach (var pick in await PicksAsync(Picks.Where(pick => numbers.Contains(pick.OrderNumber)).OrderBy(pick => pick.Id), cancellationToken).ConfigureAwait(false))
        {
            found[pick.OrderNumber] = pick;
        }

        return found;
    }

    public Task<IReadOnlyList<Pick>> WithStatusAsync(PickStatus status, CancellationToken cancellationToken = default)
    {
        var value = status.Value;
        var inStatus = Picks.Where(pick => pick.Status == value);

        // de când e în starea asta
        var ordered = status switch
        {
            PickStatus.Open => inStatus.OrderBy(pick => pick.CreatedAt),
            PickStatus.Picked => inStatus.OrderBy(pick => pick.PickedAt),
            PickStatus.Loaded => inStatus.OrderBy(pick => pick.LoadedAt),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
        };

        return PicksAsync(ordered.ThenBy(pick => pick.Id), cancellationToken);
    }

    public async Task<IReadOnlyDictionary<(string Location, string Sku), decimal>> ReservedAsync(CancellationToken cancellationToken = default)
    {
        var open = PickStatus.Open.Value;
        var reserved = await (
            from line in context.PickLines
            join pick in context.Picks on line.PickId equals pick.Id
            where pick.Status == open && line.Location != null
            group line by new { line.Location, line.Sku } into promised
            select new { Location = promised.Key.Location!, promised.Key.Sku, Quantity = promised.Sum(line => line.Quantity) })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return reserved.ToDictionary(row => (row.Location, row.Sku), row => row.Quantity);
    }

    public Task<Pick> SaveAsync(Pick pick, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                var row = PickRow.From(pick);
                var lines = row.Lines;
                row.Lines = [];
                if (pick.Id is { } id)
                {
                    // doar peste versiunea citită: altfel altcineva a salvat lista între timp
                    row.Version = pick.Version + 1;
                    context.Picks.Update(row).Property(saved => saved.Version).OriginalValue = pick.Version;
                    try
                    {
                        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (DbUpdateConcurrencyException)
                    {
                        throw pick.ChangedMeanwhile();
                    }
                    await context.PickLines.Where(line => line.PickId == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    row.Version = 1;
                    context.Picks.Add(row);
                    await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }

                foreach (var line in lines)
                {
                    line.PickId = row.Id;
                }
                context.PickLines.AddRange(lines);
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return await FindAsync(checked((int)row.Id), cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Lista de culegere {row.Id} nu s-a salvat.");
            },
            cancellationToken);

    private static async Task<IReadOnlyList<Pick>> PicksAsync(IQueryable<PickRow> picks, CancellationToken cancellationToken) =>
        [.. (await picks.ToListAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.ToPick()).OfType<Pick>()];
}
