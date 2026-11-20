using Tms.Fleet;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Fleet.Infrastructure;

/// <summary>Mașinile din tabela vehicles.</summary>
public sealed class DbFleetRepository(Database database) : IFleetRepository
{
    public async Task<IReadOnlyList<Vehicle>> AllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync("SELECT * FROM vehicles ORDER BY sort").ConfigureAwait(false);

        return [.. rows.Select(Vehicle.FromRow)];
    }
}
