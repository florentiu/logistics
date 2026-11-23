using Logistics.Fleet.Domain;

namespace Logistics.Tests.Support.InMemory;

/// <param name="fleet">Mașinile, în ordinea din flotă.</param>
public sealed class InMemoryFleet(IEnumerable<Vehicle> fleet) : IFleetRepository
{
    private readonly List<Vehicle> vehicles = [.. fleet];

    public Task<IReadOnlyList<Vehicle>> AllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Vehicle>>(vehicles);
}
