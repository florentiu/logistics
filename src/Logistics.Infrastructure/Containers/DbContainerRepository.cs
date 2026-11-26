using Logistics.Domain.Containers;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Containers;

/// <summary>Containerele urmărite (containers) și evenimentele lor (container_events).</summary>
internal sealed class DbContainerRepository(LogisticsDbContext context) : IContainerRepository
{
    public async Task<TrackedContainer?> FindAsync(ContainerNumber number, CancellationToken cancellationToken = default) =>
        (await context.Containers.FirstOrDefaultAsync(row => row.Number == number.Value, cancellationToken).ConfigureAwait(false))?.ToContainer();

    public async Task<IReadOnlyList<TrackedContainer>> AllAsync(CancellationToken cancellationToken = default) =>
    [
        .. (await context.Containers
            .OrderByDescending(row => row.Active)
            .ThenBy(row => row.Eta == null)
            .ThenBy(row => row.Eta)
            .ThenBy(row => row.Number)
            .ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(row => row.ToContainer()),
    ];

    public async Task<IReadOnlyList<TrackedContainer>> DueAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
    [
        .. (await context.Containers
            .Where(row => row.Active && row.DeliveredAt == null && (row.AskAgainAt == null || row.AskAgainAt <= now))
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(row => row.ToContainer()),
    ];

    public Task<int> TakenSinceAsync(string source, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        context.Containers.CountAsync(row => row.Source == source && row.SourceSince >= since, cancellationToken);

    public async Task<TrackedContainer> SaveAsync(TrackedContainer container, CancellationToken cancellationToken = default)
    {
        if (container.Id is not null)
        {
            // doar peste versiunea citită: altfel s-a salvat între timp
            var saved = container with { Version = container.Version + 1 };
            context.Containers.Update(ContainerRow.From(saved)).Property(row => row.Version).OriginalValue = container.Version;
            try
            {
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConcurrentChangeException($"Containerul {container.Number} s-a schimbat între timp: încarcă din nou pagina.");
            }

            return saved;
        }

        var added = ContainerRow.From(container with { Version = 1 });
        context.Containers.Add(added);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return container with { Id = checked((int)added.Id), Version = 1 };
    }

    public Task ReplaceEventsAsync(int containerId, IReadOnlyList<ContainerEvent> events, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                await context.ContainerEvents.Where(row => row.ContainerId == containerId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                context.ContainerEvents.AddRange(events.OrderBy(e => e.At).Select((e, i) => ContainerEventRow.From(containerId, i + 1, e)));
            },
            cancellationToken);

    public async Task<IReadOnlyDictionary<int, IReadOnlyList<ContainerEvent>>> EventsAsync(IReadOnlyCollection<int> containerIds, CancellationToken cancellationToken = default)
    {
        var ids = containerIds.Select(id => (long)id).ToList();
        var rows = await context.ContainerEvents
            .Where(row => ids.Contains(row.ContainerId))
            .OrderBy(row => row.ContainerId).ThenBy(row => row.Position)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return rows.GroupBy(row => checked((int)row.ContainerId))
            .ToDictionary(group => group.Key, group => (IReadOnlyList<ContainerEvent>)[.. group.Select(row => row.ToEvent())]);
    }
}
