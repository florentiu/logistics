using Logistics.Domain.Inbound;

namespace Logistics.Tests.Support.InMemory;

public sealed class InMemoryArrivals : IArrivalRepository
{
    private readonly Dictionary<int, Arrival> arrivals = [];

    public Task<Arrival?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult(arrivals.GetValueOrDefault(id));

    public Task<Arrival?> FindByNumberAsync(string number, CancellationToken cancellationToken = default) =>
        Task.FromResult(arrivals.Values.FirstOrDefault(a => a.Number == number));

    public Task<IReadOnlyList<Arrival>> OfDayAsync(DateOnly date, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Arrival>>(
        [
            .. arrivals.Values.Where(a => DateOnly.FromDateTime(a.ExpectedAt.DateTime) == date).OrderBy(a => a.ExpectedAt).ThenBy(a => a.Id),
        ]);

    public Task<Arrival?> UnloadingAtAsync(int dock, CancellationToken cancellationToken = default) =>
        Task.FromResult(arrivals.Values.FirstOrDefault(a => a.Dock == dock && a.Status == ArrivalStatus.Unloading));

    public Task<IReadOnlyList<Arrival>> UnloadingAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Arrival>>([.. arrivals.Values.Where(a => a.Dock is not null && a.Status == ArrivalStatus.Unloading).OrderBy(a => a.Dock).ThenBy(a => a.Id)]);

    public Task<IReadOnlyList<Arrival>> WithOpenIssuesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Arrival>>(
        [
            .. arrivals.Values.Where(a => a.HasOpenIssues).OrderBy(a => a.ReceivedAt).ThenBy(a => a.Id),
        ]);

    public Task<Arrival> SaveAsync(Arrival arrival, CancellationToken cancellationToken = default)
    {
        var saved = arrival with { Id = arrival.Id ?? arrivals.Count + 1 };
        arrivals[saved.Id!.Value] = saved;

        return Task.FromResult(saved);
    }
}
