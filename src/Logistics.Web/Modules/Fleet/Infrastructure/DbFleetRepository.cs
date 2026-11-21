using Logistics.Fleet;
using Logistics.Web.Infrastructure;

namespace Logistics.Web.Modules.Fleet.Infrastructure;

/// <summary>Mașinile din tabela vehicles.</summary>
public sealed class DbFleetRepository(Database database) : IFleetRepository
{
    public async Task<IReadOnlyList<Vehicle>> AllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<VehicleRow>("SELECT * FROM vehicles ORDER BY sort").ConfigureAwait(false);

        return [.. rows.Select(row => new Vehicle(row.Id, row.Plate, row.Type, row.CargoL, row.CargoW, row.CargoH, row.Driver))];
    }

    /// <summary>Un rând din vehicles (spațiul de încărcare în cm).</summary>
    private sealed record VehicleRow
    {
        public required string Id { get; init; }

        public required string Plate { get; init; }

        public required string Type { get; init; }

        public int CargoL { get; init; }

        public int CargoW { get; init; }

        public int CargoH { get; init; }

        public string? Driver { get; init; }
    }
}
