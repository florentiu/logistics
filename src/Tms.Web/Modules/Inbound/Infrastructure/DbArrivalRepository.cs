using Tms.Inbound;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Inbound.Infrastructure;

/// <summary>Sosirile (arrivals) și produsele lor (arrival_lines).</summary>
public sealed class DbArrivalRepository(Database database) : IArrivalRepository
{
    public async Task<Arrival?> FindAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await FindAsync(db, id).ConfigureAwait(false);
    }

    public async Task<Arrival?> FindByNumberAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return (await HydrateAsync(db, await db.RowsAsync("SELECT * FROM arrivals WHERE number = @number", new { number }).ConfigureAwait(false)).ConfigureAwait(false))
             is [var first, ..] ? first : null;
    }

    public async Task<IReadOnlyList<Arrival>> OfDayAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var (start, end) = DbValues.WholeDay(date);
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            "SELECT * FROM arrivals WHERE expected_at >= @start AND expected_at <= @end ORDER BY expected_at, id",
            new { start, end }).ConfigureAwait(false);

        return await HydrateAsync(db, rows).ConfigureAwait(false);
    }

    public async Task<Arrival?> UnloadingAtAsync(int dock, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            "SELECT * FROM arrivals WHERE dock = @dock AND status = @unloading",
            new { dock, unloading = ArrivalStatus.Unloading.Value }).ConfigureAwait(false);

        return (await HydrateAsync(db, rows).ConfigureAwait(false)) is [var first, ..] ? first : null;
    }

    public async Task<IReadOnlyList<Arrival>> WithOpenIssuesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            """
            SELECT * FROM arrivals
            WHERE status = ANY(@done) AND resolved_at IS NULL
              AND EXISTS (
                SELECT 1 FROM arrival_lines
                WHERE arrival_lines.arrival_id = arrivals.id
                  AND (arrival_lines.received <> arrival_lines.expected OR arrival_lines.damaged > 0))
            ORDER BY received_at, id
            """,
            new { done = new[] { ArrivalStatus.Received.Value, ArrivalStatus.Departed.Value } }).ConfigureAwait(false);

        return await HydrateAsync(db, rows).ConfigureAwait(false);
    }

    public async Task<Arrival> SaveAsync(Arrival arrival, CancellationToken cancellationToken = default)
    {
        var row = new
        {
            id = arrival.Id,
            number = arrival.Number,
            supplier = arrival.Supplier,
            supplierCui = arrival.SupplierCui,
            expectedAt = DbValues.Local(arrival.ExpectedAt),
            slotMinutes = arrival.SlotMinutes,
            dock = arrival.Dock,
            plate = arrival.Plate,
            status = arrival.Status.Value,
            announcedAt = DbValues.Local(arrival.AnnouncedAt),
            arrivedAt = DbValues.Local(arrival.ArrivedAt),
            dockedAt = DbValues.Local(arrival.DockedAt),
            receivedAt = DbValues.Local(arrival.ReceivedAt),
            departedAt = DbValues.Local(arrival.DepartedAt),
            resolvedAt = DbValues.Local(arrival.ResolvedAt),
            resolution = arrival.Resolution,
        };

        await using var db = await database.BeginAsync(cancellationToken).ConfigureAwait(false);
        int id;
        if (arrival.Id is { } existing)
        {
            id = existing;
            await db.ExecuteAsync(
                """
                UPDATE arrivals SET number = @number, supplier = @supplier, supplier_cui = @supplierCui, expected_at = @expectedAt,
                    slot_minutes = @slotMinutes, dock = @dock, plate = @plate, status = @status, announced_at = @announcedAt,
                    arrived_at = @arrivedAt, docked_at = @dockedAt, received_at = @receivedAt, departed_at = @departedAt,
                    resolved_at = @resolvedAt, resolution = @resolution
                WHERE id = @id
                """,
                row).ConfigureAwait(false);
            await db.ExecuteAsync("DELETE FROM arrival_lines WHERE arrival_id = @id", new { id }).ConfigureAwait(false);
        }
        else
        {
            id = checked((int)await db.ValueAsync<long>(
                """
                INSERT INTO arrivals (number, supplier, supplier_cui, expected_at, slot_minutes, dock, plate, status, announced_at,
                    arrived_at, docked_at, received_at, departed_at, resolved_at, resolution)
                VALUES (@number, @supplier, @supplierCui, @expectedAt, @slotMinutes, @dock, @plate, @status, @announcedAt,
                    @arrivedAt, @dockedAt, @receivedAt, @departedAt, @resolvedAt, @resolution)
                RETURNING id
                """,
                row).ConfigureAwait(false));
        }

        var lines = arrival.Lines;
        await db.ExecuteAsync(
            """
            INSERT INTO arrival_lines (arrival_id, position, code, name, unit, expected, received, damaged)
            SELECT @id, line.position, line.code, line.name, line.unit, line.expected, line.received, line.damaged
            FROM unnest(@codes, @names, @units, @expected, @received, @damaged) WITH ORDINALITY AS line (code, name, unit, expected, received, damaged, position)
            ORDER BY line.position
            """,
            new
            {
                id,
                codes = lines.Select(l => l.Code).ToArray(),
                names = lines.Select(l => l.Name).ToArray(),
                units = lines.Select(l => l.Unit).ToArray(),
                expected = lines.Select(l => l.Expected).ToArray(),
                received = lines.Select(l => l.Received).ToArray(),
                damaged = lines.Select(l => l.Damaged).ToArray(),
            }).ConfigureAwait(false);

        var saved = await FindAsync(db, id).ConfigureAwait(false) ?? throw new InvalidOperationException($"Sosirea {id} nu s-a salvat.");
        await db.CommitAsync().ConfigureAwait(false);

        return saved;
    }

    private static async Task<Arrival?> FindAsync(DbSession db, int id) =>
        (await HydrateAsync(db, await db.RowsAsync("SELECT * FROM arrivals WHERE id = @id", new { id }).ConfigureAwait(false)).ConfigureAwait(false))
             is [var first, ..] ? first : null;

    private static async Task<IReadOnlyList<Arrival>> HydrateAsync(DbSession db, IReadOnlyList<Row> rows)
    {
        if (rows.Count == 0)
        {
            return [];
        }
        var lines = (await db.RowsAsync(
                "SELECT * FROM arrival_lines WHERE arrival_id = ANY(@ids) ORDER BY position",
                new { ids = rows.Select(r => (long)r.GetInt32("id")).ToArray() }).ConfigureAwait(false))
            .ToLookup(
                line => line.GetInt32("arrival_id"),
                line => new ArrivalLine(
                    line.GetString("code"),
                    line.GetString("name"),
                    line.GetString("unit"),
                    line.GetDouble("expected"),
                    line.GetDoubleOrNull("received"),
                    line.GetDouble("damaged")));

        List<Arrival> arrivals = [];
        foreach (var row in rows)
        {
            if (ArrivalStatus.TryFrom(row.GetString("status")) is not { } status)
            {
                continue; // o stare necunoscută (date vechi): lăsată deoparte
            }
            var id = row.GetInt32("id");
            arrivals.Add(new Arrival(
                Id: id,
                Number: row.GetString("number"),
                Supplier: row.GetString("supplier"),
                SupplierCui: row.GetStringOrNull("supplier_cui"),
                ExpectedAt: row.GetTime("expected_at"),
                SlotMinutes: row.GetInt32("slot_minutes"),
                Dock: row.GetInt32OrNull("dock"),
                Plate: row.GetStringOrNull("plate"),
                Lines: [.. lines[id]],
                Status: status,
                AnnouncedAt: row.GetTime("announced_at"),
                ArrivedAt: row.GetTimeOrNull("arrived_at"),
                DockedAt: row.GetTimeOrNull("docked_at"),
                ReceivedAt: row.GetTimeOrNull("received_at"),
                DepartedAt: row.GetTimeOrNull("departed_at"),
                ResolvedAt: row.GetTimeOrNull("resolved_at"),
                Resolution: row.GetString("resolution")));
        }

        return arrivals;
    }
}
