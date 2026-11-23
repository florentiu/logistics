using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Inbound;

/// <summary>
/// Sosirile (arrivals) și produsele lor (arrival_lines). O sosire cu o stare pe care aplicația
/// n-o cunoaște se lasă deoparte.
/// </summary>
internal sealed class DbArrivalRepository(LogisticsDbContext context) : IArrivalRepository
{
    private IQueryable<ArrivalRow> Arrivals => context.Arrivals.Include(arrival => arrival.Lines);

    public async Task<Arrival?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        (await ArrivalsAsync(Arrivals.Where(arrival => arrival.Id == id), cancellationToken).ConfigureAwait(false)) is [var found, ..] ? found : null;

    public async Task<Arrival?> FindByNumberAsync(string number, CancellationToken cancellationToken = default) =>
        (await ArrivalsAsync(Arrivals.Where(arrival => arrival.Number == number), cancellationToken).ConfigureAwait(false)) is [var first, ..] ? first : null;

    public Task<IReadOnlyList<Arrival>> OfDayAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var (start, end) = RomanianClock.Day(date);

        return ArrivalsAsync(
            Arrivals.Where(arrival => arrival.ExpectedAt >= start && arrival.ExpectedAt < end).OrderBy(arrival => arrival.ExpectedAt).ThenBy(arrival => arrival.Id),
            cancellationToken);
    }

    public async Task<Arrival?> UnloadingAtAsync(int dock, CancellationToken cancellationToken = default)
    {
        var unloading = ArrivalStatus.Unloading.Value;

        return (await ArrivalsAsync(Arrivals.Where(arrival => arrival.Dock == dock && arrival.Status == unloading), cancellationToken).ConfigureAwait(false))
            is [var first, ..] ? first : null;
    }

    public Task<IReadOnlyList<Arrival>> UnloadingAsync(CancellationToken cancellationToken = default)
    {
        var unloading = ArrivalStatus.Unloading.Value;

        return ArrivalsAsync(Arrivals.Where(arrival => arrival.Dock != null && arrival.Status == unloading).OrderBy(arrival => arrival.Dock).ThenBy(arrival => arrival.Id), cancellationToken);
    }

    public Task<IReadOnlyList<Arrival>> WithOpenIssuesAsync(CancellationToken cancellationToken = default)
    {
        string[] done = [ArrivalStatus.Received.Value, ArrivalStatus.Departed.Value];

        // recepționate, nerezolvate, cu un produs venit în altă cantitate sau deteriorat
        return ArrivalsAsync(
            Arrivals
                .Where(arrival => done.Contains(arrival.Status) && arrival.ResolvedAt == null
                    && arrival.Lines.Any(line => (line.Received != null && line.Received != line.Expected) || line.Damaged > 0))
                .OrderBy(arrival => arrival.ReceivedAt)
                .ThenBy(arrival => arrival.Id),
            cancellationToken);
    }

    public Task<Arrival> SaveAsync(Arrival arrival, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                var row = ArrivalRow.From(arrival);
                var lines = row.Lines;
                row.Lines = [];
                if (arrival.Id is { } id)
                {
                    context.Arrivals.Update(row);
                    try
                    {
                        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (DbUpdateConcurrencyException missing)
                    {
                        throw new ArrivalNotFoundException($"Sosirea {arrival.Number} nu mai există.", missing);
                    }
                    await context.ArrivalLines.Where(line => line.ArrivalId == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    context.Arrivals.Add(row);
                    await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }

                foreach (var line in lines)
                {
                    line.ArrivalId = row.Id;
                }
                context.ArrivalLines.AddRange(lines);
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return await FindAsync(checked((int)row.Id), cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Sosirea {row.Id} nu s-a salvat.");
            },
            cancellationToken);

    private static async Task<IReadOnlyList<Arrival>> ArrivalsAsync(IQueryable<ArrivalRow> arrivals, CancellationToken cancellationToken) =>
        [.. (await arrivals.ToListAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.ToArrival()).OfType<Arrival>()];
}
