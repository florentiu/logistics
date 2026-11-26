using Logistics.Domain.Containers;
using Logistics.Domain.Shared;

namespace Logistics.Tests.Support.InMemory;

/// <summary>
/// Containerele urmărite în memorie, ca în bază (<c>DbContainerRepository</c>): o salvare peste o
/// versiune veche e refuzată, iar evenimentele unui container se înlocuiesc toate odată.
/// </summary>
public sealed class InMemoryContainers : IContainerRepository
{
    private readonly Dictionary<int, TrackedContainer> containers = [];

    private readonly Dictionary<int, IReadOnlyList<ContainerEvent>> events = [];

    public Task<TrackedContainer?> FindAsync(ContainerNumber number, CancellationToken cancellationToken = default) =>
        Task.FromResult(containers.Values.FirstOrDefault(c => c.Number == number));

    public Task<IReadOnlyList<TrackedContainer>> AllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TrackedContainer>>(
        [
            .. containers.Values.OrderByDescending(c => c.Active).ThenBy(c => c.Eta is null).ThenBy(c => c.Eta).ThenBy(c => c.Number.Value, StringComparer.Ordinal),
        ]);

    public Task<IReadOnlyList<TrackedContainer>> DueAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TrackedContainer>>([.. containers.Values.Where(c => c.IsDue(now)).OrderBy(c => c.Id)]);

    public Task<int> TakenSinceAsync(string source, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult(containers.Values.Count(c => c.Source == source && c.SourceSince >= since));

    public Task<TrackedContainer> SaveAsync(TrackedContainer container, CancellationToken cancellationToken = default)
    {
        if (container.Id is { } id && containers[id].Version != container.Version)
        {
            throw new ConcurrentChangeException($"Containerul {container.Number} s-a schimbat între timp.");
        }
        var saved = container with { Id = container.Id ?? containers.Count + 1, Version = container.Version + 1 };
        containers[saved.Id!.Value] = saved;

        return Task.FromResult(saved);
    }

    public Task ReplaceEventsAsync(int containerId, IReadOnlyList<ContainerEvent> events, CancellationToken cancellationToken = default)
    {
        this.events[containerId] = [.. events.OrderBy(e => e.At)];

        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<int, IReadOnlyList<ContainerEvent>>> EventsAsync(IReadOnlyCollection<int> containerIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<int, IReadOnlyList<ContainerEvent>>>(
            containerIds.Where(events.ContainsKey).ToDictionary(id => id, id => events[id]));
}

/// <summary>Alegerea surselor, în memorie.</summary>
public sealed class InMemoryContainerSettings : IContainerSettings
{
    public ContainerSettings Saved { get; private set; } = ContainerSettings.None;

    public Task<ContainerSettings> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(Saved);

    public Task SaveAsync(ContainerSettings settings, CancellationToken cancellationToken = default)
    {
        Saved = settings;

        return Task.CompletedTask;
    }
}

/// <summary>Secretele firmei, în memorie (fără protecție: e doar pentru teste).</summary>
public sealed class InMemorySecrets : ISecrets
{
    private readonly Dictionary<string, string> values = [];

    public Task<string?> GetAsync(string name, CancellationToken cancellationToken = default) => Task.FromResult(values.GetValueOrDefault(name));

    public Task SetAsync(string name, string? value, CancellationToken cancellationToken = default)
    {
        if (value is null)
        {
            values.Remove(name);
        }
        else
        {
            values[name] = value;
        }

        return Task.CompletedTask;
    }
}
