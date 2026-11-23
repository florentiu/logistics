using Logistics.Platform.Data;
using Logistics.Platform.Modules;
using Logistics.Warehouse.Domain;

namespace Logistics.Warehouse.Infrastructure;

/// <summary>
/// Listele de culegere (picks) și rândurile lor (pick_lines). Fiecare salvare crește versiunea
/// listei (<c>version</c>); una peste o versiune veche e refuzată.
/// </summary>
public sealed class DbPickRepository(Database database) : IPickRepository
{
    public async Task<Pick?> FindAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await FindAsync(db, id).ConfigureAwait(false);
    }

    public async Task<Pick?> ForOrderAsync(string orderNumber, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<PickRow>("SELECT * FROM picks WHERE order_number = @orderNumber", new { orderNumber }).ConfigureAwait(false);

        return (await HydrateAsync(db, rows).ConfigureAwait(false)) is [var first, ..] ? first : null;
    }

    public async Task<IReadOnlyDictionary<string, Pick>> ForOrdersAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<PickRow>(
            "SELECT * FROM picks WHERE order_number = ANY(@numbers) ORDER BY id",
            new { numbers = orderNumbers.Distinct().ToArray() }).ConfigureAwait(false);

        var found = new OrderedDictionary<string, Pick>();
        foreach (var pick in await HydrateAsync(db, rows).ConfigureAwait(false))
        {
            found[pick.OrderNumber] = pick;
        }

        return found;
    }

    public async Task<IReadOnlyList<Pick>> WithStatusAsync(PickStatus status, CancellationToken cancellationToken = default)
    {
        // de când e în starea asta
        var since = status switch
        {
            PickStatus.Open => "created_at",
            PickStatus.Picked => "picked_at",
            PickStatus.Loaded => "loaded_at",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
        };
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<PickRow>($"SELECT * FROM picks WHERE status = @status ORDER BY {since}, id", new { status = status.Value }).ConfigureAwait(false);

        return await HydrateAsync(db, rows).ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<(string Location, string Sku), decimal>> ReservedAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<(string Location, string Sku, decimal Quantity)>(
            """
            SELECT pick_lines.location, pick_lines.sku, SUM(pick_lines.quantity) AS quantity
            FROM pick_lines JOIN picks ON picks.id = pick_lines.pick_id
            WHERE picks.status = @open AND pick_lines.location IS NOT NULL
            GROUP BY pick_lines.location, pick_lines.sku
            """,
            new { open = PickStatus.Open.Value }).ConfigureAwait(false);

        return rows.ToDictionary(row => (row.Location, row.Sku), row => row.Quantity);
    }

    public async Task<Pick> SaveAsync(Pick pick, CancellationToken cancellationToken = default)
    {
        var row = new
        {
            id = pick.Id,
            orderNumber = pick.OrderNumber,
            client = pick.Client,
            status = pick.Status.Value,
            createdAt = pick.CreatedAt,
            pickedAt = pick.PickedAt,
            loadedAt = pick.LoadedAt,
            picker = pick.Picker,
            version = pick.Version,
        };

        await using var db = await database.BeginAsync(cancellationToken).ConfigureAwait(false);
        int id;
        if (pick.Id is { } existing)
        {
            id = existing;
            // doar peste versiunea citită: altfel altcineva a salvat lista între timp
            var updated = await db.ExecuteAsync(
                """
                UPDATE picks SET order_number = @orderNumber, client = @client, status = @status, created_at = @createdAt,
                    picked_at = @pickedAt, loaded_at = @loadedAt, picker = @picker, version = version + 1
                WHERE id = @id AND version = @version
                """,
                row).ConfigureAwait(false);
            if (updated == 0)
            {
                throw pick.ChangedMeanwhile();
            }
            await db.ExecuteAsync("DELETE FROM pick_lines WHERE pick_id = @id", new { id }).ConfigureAwait(false);
        }
        else
        {
            id = checked((int)await db.ValueAsync<long>(
                """
                INSERT INTO picks (order_number, client, status, created_at, picked_at, loaded_at, picker)
                VALUES (@orderNumber, @client, @status, @createdAt, @pickedAt, @loadedAt, @picker)
                RETURNING id
                """,
                row).ConfigureAwait(false));
        }

        var lines = pick.Lines;
        await db.ExecuteAsync(
            """
            INSERT INTO pick_lines (pick_id, position, sku, name, unit, quantity, location, picked)
            SELECT @id, line.position, line.sku, line.name, line.unit, line.quantity, line.location, line.picked
            FROM unnest(@skus, @names, @units, @quantities, @locations, @picked) WITH ORDINALITY AS line (sku, name, unit, quantity, location, picked, position)
            ORDER BY line.position
            """,
            new
            {
                id,
                skus = lines.Select(l => l.Sku).ToArray(),
                names = lines.Select(l => l.Name).ToArray(),
                units = lines.Select(l => l.Unit).ToArray(),
                quantities = lines.Select(l => l.Quantity).ToArray(),
                locations = lines.Select(l => l.Location).ToArray(),
                picked = lines.Select(l => l.Picked).ToArray(),
            }).ConfigureAwait(false);

        var saved = await FindAsync(db, id).ConfigureAwait(false) ?? throw new InvalidOperationException($"Lista de culegere {id} nu s-a salvat.");
        await db.CommitAsync().ConfigureAwait(false);

        return saved;
    }

    private static async Task<Pick?> FindAsync(DbSession db, int id) =>
        (await HydrateAsync(db, await db.QueryAsync<PickRow>("SELECT * FROM picks WHERE id = @id", new { id }).ConfigureAwait(false)).ConfigureAwait(false))
             is [var first, ..] ? first : null;

    private static async Task<IReadOnlyList<Pick>> HydrateAsync(DbSession db, IReadOnlyList<PickRow> rows)
    {
        if (rows.Count == 0)
        {
            return [];
        }
        var lines = (await db.QueryAsync<LineRow>(
                "SELECT * FROM pick_lines WHERE pick_id = ANY(@ids) ORDER BY position",
                new { ids = rows.Select(r => r.Id).ToArray() }).ConfigureAwait(false))
            .ToLookup(
                line => line.PickId,
                line => new PickLine(line.Sku, line.Name, line.Unit, line.Quantity, line.Location, line.Picked));

        List<Pick> picks = [];
        foreach (var row in rows)
        {
            if (PickStatus.TryFrom(row.Status) is { } status) // o stare pe care aplicația n-o cunoaște: lăsată deoparte
            {
                picks.Add(new Pick(
                    checked((int)row.Id),
                    row.OrderNumber,
                    row.Client,
                    status,
                    [.. lines[row.Id]],
                    row.CreatedAt,
                    row.PickedAt,
                    row.LoadedAt,
                    row.Picker,
                    row.Version));
            }
        }

        return picks;
    }

    /// <summary>Un rând din picks.</summary>
    private sealed record PickRow
    {
        public long Id { get; init; }

        public required string OrderNumber { get; init; }

        public required string Client { get; init; }

        public required string Status { get; init; }

        public DateTimeOffset CreatedAt { get; init; }

        public DateTimeOffset? PickedAt { get; init; }

        public DateTimeOffset? LoadedAt { get; init; }

        public string Picker { get; init; } = "";

        public int Version { get; init; }
    }

    /// <summary>Un rând din pick_lines.</summary>
    private sealed record LineRow
    {
        public long PickId { get; init; }

        public required string Sku { get; init; }

        public required string Name { get; init; }

        public required string Unit { get; init; }

        public decimal Quantity { get; init; }

        public string? Location { get; init; }

        public decimal? Picked { get; init; }
    }
}
