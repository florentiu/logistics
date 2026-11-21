using Logistics.Loading;
using Logistics.Web.Infrastructure;

namespace Logistics.Web.Modules.Loading.Infrastructure;

/// <summary>Încărcăturile încărcate (tabela loads).</summary>
public sealed class DbLoadRepository(Database database) : ILoadRepository
{
    public async Task<IReadOnlyDictionary<string, Loaded>> OnAsync(DateOnly planDate, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<LoadRow>("SELECT * FROM loads WHERE plan_date = @planDate ORDER BY id", new { planDate }).ConfigureAwait(false);

        return new OrderedDictionary<string, Loaded>(rows.Select(row => KeyValuePair.Create(
            row.LoadKey,
            new Loaded(row.PlanDate, row.LoadKey, row.Title, row.Orders, row.Parcels, row.LoadedAt, row.UserName))));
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
                day = loaded.PlanDate,
                key = loaded.Key,
                title = loaded.Title,
                orders = loaded.Orders,
                parcels = loaded.Parcels,
                at = loaded.At,
                by = loaded.By,
            }).ConfigureAwait(false);
    }

    /// <summary>Un rând din loads.</summary>
    private sealed record LoadRow
    {
        public DateOnly PlanDate { get; init; }

        public required string LoadKey { get; init; }

        public required string Title { get; init; }

        public int Orders { get; init; }

        public int Parcels { get; init; }

        public DateTimeOffset LoadedAt { get; init; }

        public required string UserName { get; init; }
    }
}
