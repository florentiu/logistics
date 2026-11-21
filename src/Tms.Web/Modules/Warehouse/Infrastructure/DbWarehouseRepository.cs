using System.Text;
using Tms.Shared;
using Tms.Warehouse;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Warehouse.Infrastructure;

/// <summary>Locațiile (locations), stocul pe locații (stock) și registrul mișcărilor (stock_moves).</summary>
/// <remarks>
/// Stocul unui produs se ține pe loc cu o blocare PostgreSQL pe tranzacție
/// (<c>pg_advisory_xact_lock</c>): <see cref="LockSpace"/> și numărul produsului
/// (<see cref="LockKey"/>). Se termină singură la commit sau la anulare.
/// </remarks>
public sealed class DbWarehouseRepository(Database database) : IWarehouseRepository
{
    /// <summary>Primul număr al blocărilor de stoc (al doilea e produsul), ca să nu se amestece cu altele.</summary>
    internal const int LockSpace = 0x53544B; // „STK”

    /// <summary>Sub cât o cantitate e zero (3 zecimale, ca în tabele).</summary>
    private const double Epsilon = 0.0005;

    /// <summary>
    /// Numărul blocării unui produs: același cod dă mereu același număr (FNV-1a pe UTF-8), pe
    /// orice instanță a aplicației.
    /// </summary>
    /// <remarks>Două coduri pot da același număr: se așteaptă atunci unul pe altul fără să fie nevoie, dar nimic nu se strică.</remarks>
    internal static int LockKey(string productCode)
    {
        var hash = 2166136261u;
        foreach (var octet in Encoding.UTF8.GetBytes(productCode))
        {
            hash = unchecked((hash ^ octet) * 16777619u);
        }

        return unchecked((int)hash);
    }

    public async Task LockAsync(IReadOnlyCollection<string> productCodes, CancellationToken cancellationToken = default)
    {
        if (!database.InUnitOfWork)
        {
            throw new InvalidOperationException("Stocul se ține pe loc doar într-o unitate de lucru: în afara ei, blocarea s-ar termina imediat.");
        }
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        // mereu în ordinea numerelor: două unități nu se pot aștepta una pe alta
        foreach (var key in productCodes.Select(LockKey).Distinct().Order())
        {
            await db.ExecuteAsync("SELECT pg_advisory_xact_lock(@space, @key)", new { space = LockSpace, key }).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<Location>> LocationsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(
            // rafturile întâi, apoi recepția și expedierea
            """
            SELECT * FROM locations
            ORDER BY CASE WHEN code IN (@receiving, @dispatch) THEN 1 ELSE 0 END, rack_row, rack_column, rack_level
            """,
            new { receiving = Location.ReceivingCode, dispatch = Location.DispatchCode }).ConfigureAwait(false);

        return [.. rows.Select(ToLocation)];
    }

    public async Task<Location?> LocationAsync(string code, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.RowAsync("SELECT * FROM locations WHERE code = @code", new { code }).ConfigureAwait(false);

        return row is null ? null : ToLocation(row);
    }

    public async Task SaveLocationAsync(Location location, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            INSERT INTO locations (code, rack_row, rack_column, rack_level, blocked_reason) VALUES (@code, @row, @column, @level, @blockedReason)
            ON CONFLICT (code) DO UPDATE SET rack_row = EXCLUDED.rack_row, rack_column = EXCLUDED.rack_column,
                rack_level = EXCLUDED.rack_level, blocked_reason = EXCLUDED.blocked_reason
            """,
            new { code = location.Code, row = location.Row, column = location.Column, level = location.Level, blockedReason = location.BlockedReason }).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<StockItem>> StockAsync(CancellationToken cancellationToken = default) =>
        ItemsAsync("SELECT * FROM stock ORDER BY product_code, location", null, cancellationToken);

    public Task<IReadOnlyList<StockItem>> StockAtAsync(string location, CancellationToken cancellationToken = default) =>
        ItemsAsync("SELECT * FROM stock WHERE location = @location ORDER BY product_code", new { location }, cancellationToken);

    public Task<IReadOnlyList<StockItem>> StockOfAsync(string productCode, CancellationToken cancellationToken = default) =>
        ItemsAsync("SELECT * FROM stock WHERE product_code = @productCode ORDER BY since, location", new { productCode }, cancellationToken);

    public async Task RecordAsync(StockMove move, CancellationToken cancellationToken = default)
    {
        await using var db = await database.BeginAsync(cancellationToken).ConfigureAwait(false);
        if (move.From is not null)
        {
            await ChangeAsync(db, move.From, move, -move.Quantity).ConfigureAwait(false);
        }
        if (move.To is not null)
        {
            await ChangeAsync(db, move.To, move, move.Quantity).ConfigureAwait(false);
        }
        await db.ExecuteAsync(
            """
            INSERT INTO stock_moves (at, kind, product_code, product_name, unit, quantity, from_location, to_location, reference, user_name)
            VALUES (@at, @kind, @productCode, @productName, @unit, @quantity, @from, @to, @reference, @userName)
            """,
            new
            {
                at = DbValues.Local(move.At),
                kind = move.Kind.Value,
                productCode = move.ProductCode,
                productName = move.ProductName,
                unit = move.Unit,
                quantity = move.Quantity,
                from = move.From,
                to = move.To,
                reference = move.Reference,
                userName = move.UserName,
            }).ConfigureAwait(false);
        await db.CommitAsync().ConfigureAwait(false);
    }

    public async Task<bool> HasReceiptAsync(string reference, string productCode, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        return await db.ValueAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM stock_moves WHERE kind = @receipt AND reference = @reference AND product_code = @productCode)",
            new { receipt = MoveKind.Receipt.Value, reference, productCode }).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<StockMove>> ReceiptsBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
        MovesAsync(
            "SELECT * FROM stock_moves WHERE kind = @receipt AND at > @from AND at <= @to ORDER BY at, id",
            new { receipt = MoveKind.Receipt.Value, from = DbValues.Local(from), to = DbValues.Local(to) },
            cancellationToken);

    public Task<IReadOnlyList<StockMove>> MovesOnAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        var (start, end) = DbValues.WholeDay(day);

        return MovesAsync("SELECT * FROM stock_moves WHERE at >= @start AND at <= @end ORDER BY at DESC, id DESC", new { start, end }, cancellationToken);
    }

    private async Task<IReadOnlyList<StockMove>> MovesAsync(string sql, object parameters, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(sql, parameters).ConfigureAwait(false);

        List<StockMove> moves = [];
        foreach (var row in rows)
        {
            if (MoveKind.TryFrom(row.GetString("kind")) is { } kind) // un fel de mișcare necunoscut (date vechi): lăsat deoparte
            {
                moves.Add(new StockMove(
                    row.GetTime("at"),
                    kind,
                    row.GetString("product_code"),
                    row.GetString("product_name"),
                    row.GetString("unit"),
                    row.GetDouble("quantity"),
                    row.GetStringOrNull("from_location"),
                    row.GetStringOrNull("to_location"),
                    row.GetString("reference"),
                    row.GetString("user_name")));
            }
        }

        return moves;
    }

    /// <summary>
    /// Schimbă cât e dintr-un produs într-o locație; ce ajunge la zero dispare din stoc. Ce ar
    /// ieși negativ e refuzat: nu se scoate ce nu e.
    /// </summary>
    private static async Task ChangeAsync(DbSession db, string location, StockMove move, double delta)
    {
        var key = new { location, productCode = move.ProductCode };
        var current = await db.ValueAsync<double?>(
            "SELECT quantity FROM stock WHERE location = @location AND product_code = @productCode FOR UPDATE",
            key).ConfigureAwait(false);
        var quantity = (current ?? 0.0) + delta;
        if (quantity < -Epsilon)
        {
            throw new InvalidStockMoveException(
                $"Pe {location} sunt doar {Texts.Number(current ?? 0.0)} {move.Unit} de {move.ProductName}: nu se pot scoate {Texts.Number(-delta)}.");
        }

        if (quantity <= Epsilon)
        {
            await db.ExecuteAsync("DELETE FROM stock WHERE location = @location AND product_code = @productCode", key).ConfigureAwait(false);

            return;
        }
        await db.ExecuteAsync(
            """
            INSERT INTO stock (location, product_code, product_name, unit, quantity, since)
            VALUES (@location, @productCode, @productName, @unit, @quantity, @since)
            ON CONFLICT (location, product_code) DO UPDATE SET product_name = EXCLUDED.product_name, unit = EXCLUDED.unit,
                quantity = EXCLUDED.quantity, since = EXCLUDED.since
            """,
            new
            {
                location,
                productCode = move.ProductCode,
                productName = move.ProductName,
                unit = move.Unit,
                quantity = Rounding.Round(quantity, 3),
                since = DbValues.Local(move.At),
            }).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<StockItem>> ItemsAsync(string sql, object? parameters, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.RowsAsync(sql, parameters).ConfigureAwait(false);

        return
        [
            .. rows.Select(row => new StockItem(
                row.GetString("location"),
                row.GetString("product_code"),
                row.GetString("product_name"),
                row.GetString("unit"),
                row.GetDouble("quantity"),
                row.GetTime("since"))),
        ];
    }

    private static Location ToLocation(Row row) =>
        new(row.GetString("code"), row.GetString("rack_row"), row.GetInt32("rack_column"), row.GetInt32("rack_level"), row.GetStringOrNull("blocked_reason"));
}
