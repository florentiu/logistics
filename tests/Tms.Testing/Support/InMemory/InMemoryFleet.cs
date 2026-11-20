using Tms.Fleet;
using Tms.Shared;

namespace Tms.Tests.Support.InMemory;

/// <param name="rows">Rânduri ca în tabela vehicles.</param>
public sealed class InMemoryFleet(IEnumerable<Row> rows) : IFleetRepository
{
    private readonly List<Vehicle> vehicles = [.. rows.OrderBy(r => r.GetInt32("sort")).Select(Vehicle.FromRow)];

    public Task<IReadOnlyList<Vehicle>> AllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Vehicle>>(vehicles);
}
