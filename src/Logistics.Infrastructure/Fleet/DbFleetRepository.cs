using Logistics.Domain.Fleet;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Fleet;

/// <summary>Mașinile din tabela vehicles, în ordinea lor.</summary>
internal sealed class DbFleetRepository(LogisticsDbContext context) : IFleetRepository
{
    public async Task<IReadOnlyList<Vehicle>> AllAsync(CancellationToken cancellationToken = default) =>
        [.. (await context.Vehicles.OrderBy(vehicle => vehicle.Sort).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.ToVehicle())];
}
