using Logistics.Loading.Domain;

namespace Logistics.Tests.Support.InMemory;

public sealed class InMemoryLoads : ILoadRepository
{
    /// <summary>Zi → cheie → încărcătura.</summary>
    private readonly Dictionary<DateOnly, OrderedDictionary<string, Loaded>> days = [];

    public Task<IReadOnlyDictionary<string, Loaded>> OnAsync(DateOnly planDate, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, Loaded>>(
            days.TryGetValue(planDate, out var day) ? new OrderedDictionary<string, Loaded>(day) : new OrderedDictionary<string, Loaded>());

    public Task SaveAsync(Loaded loaded, CancellationToken cancellationToken = default)
    {
        if (!days.TryGetValue(loaded.PlanDate, out var day))
        {
            days[loaded.PlanDate] = day = [];
        }
        day[loaded.Key] = loaded;

        return Task.CompletedTask;
    }
}
