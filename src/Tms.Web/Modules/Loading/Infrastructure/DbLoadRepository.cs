using Tms.Loading;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Loading.Infrastructure;

/// <summary>Încărcăturile încărcate (tabela loads).</summary>
public sealed class DbLoadRepository(Database database) : ILoadRepository
{
    public async Task<IReadOnlyDictionary<string, Loaded>> OnAsync(DateOnly planDate, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync("SELECT * FROM loads WHERE plan_date = @day ORDER BY id", new { day = DbValues.Day(planDate) }).ConfigureAwait(false);

        var found = new OrderedDictionary<string, Loaded>();
        foreach (var row in rows)
        {
            found[row.GetString("load_key")] = new Loaded(
                row.GetDay("plan_date"),
                row.GetString("load_key"),
                row.GetString("title"),
                row.GetInt32("orders"),
                row.GetInt32("parcels"),
                row.GetTime("loaded_at"),
                row.GetString("user_name"));
        }

        return found;
    }

    public async Task SaveAsync(Loaded loaded, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            INSERT INTO loads (plan_date, load_key, title, orders, parcels, loaded_at, user_name)
            VALUES (@day, @key, @title, @orders, @parcels, @at, @by)
            """,
            new
            {
                day = DbValues.Day(loaded.PlanDate),
                key = loaded.Key,
                title = loaded.Title,
                orders = loaded.Orders,
                parcels = loaded.Parcels,
                at = DbValues.Local(loaded.At),
                by = loaded.By,
            }).ConfigureAwait(false);
    }
}
