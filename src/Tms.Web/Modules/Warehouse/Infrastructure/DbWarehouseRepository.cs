using System.Text;
using Tms.Shared;
using Tms.Warehouse;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Warehouse.Infrastructure;

/// <summary>Locațiile (locations), stocul pe locații (stock) și registrul mișcărilor (stock_moves).</summary>
/// <remarks>
/// <para>
/// Stocul e ținut pe loturi de intrare: un rând din <c>stock</c> e marfa unui produs dintr-o
/// locație intrată în depozit la aceeași oră (<c>since</c>, ora recepției). O recepție face un
/// lot nou; o mișcare ia din locația de plecare loturile cele mai vechi întâi și le duce, cu ora
/// lor, în locația de sosire. Afară se vede un singur <see cref="StockItem"/> pe locație și
/// produs, cu ora celui mai vechi lot: după ea se culege întâi (FIFO), oricât s-ar fi mutat
/// marfa și oricât s-ar fi luat dintr-un raft.
/// </para>
/// <para>
/// Stocul unui produs se ține pe loc cu o blocare PostgreSQL pe tranzacție
/// (<c>pg_advisory_xact_lock</c>): <see cref="LockSpace"/> și numărul produsului
/// (<see cref="LockKey"/>). Se termină singură la commit sau la anulare.
/// </para>
/// </remarks>
public sealed class DbWarehouseRepository(Database database) : IWarehouseRepository
{
    /// <summary>Primul număr al blocărilor de stoc (al doilea e produsul), ca să nu se amestece cu altele.</summary>
    internal const int LockSpace = 0x53544B; // „STK”

    /// <summary>Sub cât o cantitate e zero (3 zecimale, ca în tabele).</summary>
    private const double Epsilon = 0.0005;

    /// <summary>
    /// Loturile adunate pe locație și produs: cantitatea lor, ora celui mai vechi și numele și
    /// unitatea celui mai nou (cum le știe acum ERP-ul).
    /// </summary>
    private const string Items =
        """
        SELECT location, product_code,
            (array_agg(product_name ORDER BY since DESC))[1] AS product_name,
            (array_agg(unit ORDER BY since DESC))[1] AS unit,
            SUM(quantity) AS quantity, MIN(since) AS since
        FROM stock
        """;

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
        var rows = await db.QueryAsync<LocationRow>(
            // rafturile întâi, apoi recepția și expedierea
            """
            SELECT * FROM locations
            ORDER BY CASE WHEN code IN (@receiving, @dispatch) THEN 1 ELSE 0 END, rack_row, rack_column, rack_level
            """,
            new { receiving = Location.ReceivingCode, dispatch = Location.DispatchCode }).ConfigureAwait(false);

        return [.. rows.Select(row => row.ToLocation())];
    }

    public async Task<Location?> LocationAsync(string code, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.FirstOrDefaultAsync<LocationRow>("SELECT * FROM locations WHERE code = @code", new { code }).ConfigureAwait(false);

        return row?.ToLocation();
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
        ItemsAsync($"{Items} GROUP BY location, product_code ORDER BY product_code, location", null, cancellationToken);

    public Task<IReadOnlyList<StockItem>> StockAtAsync(string location, CancellationToken cancellationToken = default) =>
        ItemsAsync($"{Items} WHERE location = @location GROUP BY location, product_code ORDER BY product_code", new { location }, cancellationToken);

    public Task<IReadOnlyList<StockItem>> StockOfAsync(string productCode, CancellationToken cancellationToken = default) =>
        ItemsAsync($"{Items} WHERE product_code = @productCode GROUP BY location, product_code ORDER BY MIN(since), location", new { productCode }, cancellationToken);

    public async Task RecordAsync(StockMove move, CancellationToken cancellationToken = default)
    {
        await using var db = await database.BeginAsync(cancellationToken).ConfigureAwait(false);
        // o recepție aduce un lot nou, de acum; altfel marfa pleacă de undeva, cu loturile ei
        IReadOnlyList<Lot> lots = move.From is { } from
            ? await TakeAsync(db, from, move).ConfigureAwait(false)
            : [new Lot(move.At, move.Quantity)];
        if (move.To is { } to)
        {
            foreach (var lot in lots)
            {
                await PutAsync(db, to, move, lot).ConfigureAwait(false);
            }
        }
        await db.ExecuteAsync(
            """
            INSERT INTO stock_moves (at, kind, product_code, product_name, unit, quantity, from_location, to_location, reference, user_name)
            VALUES (@at, @kind, @productCode, @productName, @unit, @quantity, @from, @to, @reference, @userName)
            """,
            new
            {
                at = move.At,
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
            new { receipt = MoveKind.Receipt.Value, from, to },
            cancellationToken);

    public Task<IReadOnlyList<StockMove>> MovesOnAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        var (start, end) = RomanianClock.Day(day);

        return MovesAsync("SELECT * FROM stock_moves WHERE at >= @start AND at < @end ORDER BY at DESC, id DESC", new { start, end }, cancellationToken);
    }

    private async Task<IReadOnlyList<StockMove>> MovesAsync(string sql, object parameters, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<MoveRow>(sql, parameters).ConfigureAwait(false);

        List<StockMove> moves = [];
        foreach (var row in rows)
        {
            if (MoveKind.TryFrom(row.Kind) is { } kind) // un fel de mișcare pe care aplicația n-o cunoaște: lăsat deoparte
            {
                moves.Add(new StockMove(
                    row.At,
                    kind,
                    row.ProductCode,
                    row.ProductName,
                    row.Unit,
                    (double)row.Quantity,
                    row.FromLocation,
                    row.ToLocation,
                    row.Reference,
                    row.UserName));
            }
        }

        return moves;
    }

    /// <summary>
    /// Scoate cantitatea mișcării din locație, din loturile cele mai vechi întâi, și le dă înapoi:
    /// cât s-a luat din fiecare, cu ora lui de recepție. Un lot golit dispare. Ce ar lăsa locația
    /// pe minus e refuzat: nu se scoate ce nu e.
    /// </summary>
    private static async Task<List<Lot>> TakeAsync(DbSession db, string location, StockMove move)
    {
        var rows = await db.QueryAsync<(long Id, decimal Quantity, DateTimeOffset Since)>(
            "SELECT id, quantity, since FROM stock WHERE location = @location AND product_code = @productCode ORDER BY since FOR UPDATE",
            new { location, productCode = move.ProductCode }).ConfigureAwait(false);
        var available = rows.Sum(row => (double)row.Quantity);
        if (available - move.Quantity < -Epsilon)
        {
            throw new InvalidStockMoveException(
                $"Pe {location} sunt doar {Texts.Number(available)} {move.Unit} de {move.ProductName}: nu se pot scoate {Texts.Number(move.Quantity)}.");
        }

        var taken = new List<Lot>();
        var need = move.Quantity;
        foreach (var row in rows)
        {
            if (need <= Epsilon)
            {
                break;
            }
            var id = row.Id;
            var quantity = (double)row.Quantity;
            var take = Math.Min(need, quantity);
            if (quantity - take <= Epsilon)
            {
                take = quantity; // tot lotul (și praful de sub o miime)
                await db.ExecuteAsync("DELETE FROM stock WHERE id = @id", new { id }).ConfigureAwait(false);
            }
            else
            {
                await db.ExecuteAsync("UPDATE stock SET quantity = @rest WHERE id = @id", new { id, rest = Rounding.Round(quantity - take, 3) }).ConfigureAwait(false);
            }
            taken.Add(new Lot(row.Since, take));
            need -= take;
        }

        return taken;
    }

    /// <summary>Pune lotul în locație, cu ora lui de recepție: lângă un lot de aceeași oră se adună.</summary>
    private static async Task PutAsync(DbSession db, string location, StockMove move, Lot lot)
    {
        var quantity = Rounding.Round(lot.Quantity, 3);
        if (quantity <= Epsilon)
        {
            return;
        }
        await db.ExecuteAsync(
            """
            INSERT INTO stock (location, product_code, product_name, unit, quantity, since)
            VALUES (@location, @productCode, @productName, @unit, @quantity, @since)
            ON CONFLICT (location, product_code, since) DO UPDATE SET quantity = stock.quantity + EXCLUDED.quantity,
                product_name = EXCLUDED.product_name, unit = EXCLUDED.unit
            """,
            new
            {
                location,
                productCode = move.ProductCode,
                productName = move.ProductName,
                unit = move.Unit,
                quantity,
                since = lot.Since,
            }).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<StockItem>> ItemsAsync(string sql, object? parameters, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<(string Location, string ProductCode, string ProductName, string Unit, decimal Quantity, DateTimeOffset Since)>(sql, parameters).ConfigureAwait(false);

        return [.. rows.Select(row => new StockItem(row.Location, row.ProductCode, row.ProductName, row.Unit, (double)row.Quantity, row.Since))];
    }

    /// <summary>Marfa unui lot luată dintr-o locație: ora recepției ei și cât.</summary>
    private readonly record struct Lot(DateTimeOffset Since, double Quantity);

    /// <summary>Un rând din locations.</summary>
    private sealed record LocationRow
    {
        public required string Code { get; init; }

        public string RackRow { get; init; } = "";

        public short RackColumn { get; init; }

        public short RackLevel { get; init; }

        public string? BlockedReason { get; init; }

        public Location ToLocation() => new(Code, RackRow, RackColumn, RackLevel, BlockedReason);
    }

    /// <summary>Un rând din stock_moves.</summary>
    private sealed record MoveRow
    {
        public DateTimeOffset At { get; init; }

        public required string Kind { get; init; }

        public required string ProductCode { get; init; }

        public required string ProductName { get; init; }

        public required string Unit { get; init; }

        public decimal Quantity { get; init; }

        public string? FromLocation { get; init; }

        public string? ToLocation { get; init; }

        public string Reference { get; init; } = "";

        public required string UserName { get; init; }
    }
}
