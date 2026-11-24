using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>Locațiile (locations), stocul pe locații (stock) și registrul mișcărilor (stock_moves).</summary>
/// <remarks>
/// <para>
/// Stocul e ținut pe loturi de intrare (<see cref="StockRow"/>): un rând e marfa unui produs
/// dintr-o locație intrată în depozit la aceeași oră (ora recepției). O recepție face un lot nou;
/// o mișcare ia din locația de plecare loturile cele mai vechi întâi și le duce, cu ora lor, în
/// locația de sosire. Afară se vede un singur <see cref="StockItem"/> pe locație și produs, cu
/// ora celui mai vechi lot: după ea se culege întâi (FIFO), oricât s-ar fi mutat marfa și oricât
/// s-ar fi luat dintr-un raft.
/// </para>
/// <para>
/// Stocul unui produs se ține pe loc cu o blocare cu nume (<see cref="LogisticsDbContext.HoldAsync"/>,
/// <c>stock:{cod}</c>), până la sfârșitul unității de lucru. Merge la fel pe orice server.
/// </para>
/// </remarks>
internal sealed class DbWarehouseRepository(LogisticsDbContext context) : IWarehouseRepository
{
    /// <summary>Numele blocării stocului unui produs (<see cref="LogisticsDbContext.HoldAsync"/>).</summary>
    internal static string LockName(string productCode) => $"stock:{productCode}";

    public Task LockAsync(IReadOnlyCollection<string> productCodes, CancellationToken cancellationToken = default) =>
        context.HoldAsync(productCodes.Select(LockName), cancellationToken);

    /// <summary>Numele blocării unei locații (<see cref="LogisticsDbContext.HoldAsync"/>).</summary>
    internal static string LocationLockName(string code) => $"location:{code}";

    public Task LockLocationsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default) =>
        context.HoldAsync(codes.Select(LocationLockName), cancellationToken);

    public async Task<IReadOnlyList<Location>> LocationsAsync(CancellationToken cancellationToken = default) =>
    [
        .. (await context.Locations
            // rafturile întâi, apoi recepția și expedierea
            .OrderBy(location => location.Code == Location.ReceivingCode || location.Code == Location.DispatchCode ? 1 : 0)
            .ThenBy(location => location.RackRow)
            .ThenBy(location => location.RackColumn)
            .ThenBy(location => location.RackLevel)
            .ToListAsync(cancellationToken).ConfigureAwait(false))
        .Select(row => row.ToLocation()),
    ];

    public async Task<Location?> LocationAsync(string code, CancellationToken cancellationToken = default) =>
        (await context.Locations.FirstOrDefaultAsync(location => location.Code == code, cancellationToken).ConfigureAwait(false))?.ToLocation();

    public Task SaveLocationAsync(Location location, CancellationToken cancellationToken = default) =>
        context.AddOrUpdateAsync(LocationRow.From(location), cancellationToken);

    public Task AddLocationsAsync(IReadOnlyList<Location> locations, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            () =>
            {
                context.Locations.AddRange(locations.Select(LocationRow.From));

                return Task.CompletedTask;
            },
            cancellationToken);

    public Task RemoveLocationsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default) =>
        codes.Count == 0
            ? Task.CompletedTask
            : context.WriteAsync(() => context.Locations.Where(location => codes.Contains(location.Code)).ExecuteDeleteAsync(cancellationToken), cancellationToken);

    public Task<IReadOnlyList<StockItem>> StockAsync(CancellationToken cancellationToken = default) =>
        ItemsAsync(Items(context.Stock).OrderBy(item => item.ProductCode).ThenBy(item => item.Location), cancellationToken);

    public Task<IReadOnlyList<StockItem>> StockAtAsync(string location, CancellationToken cancellationToken = default) =>
        ItemsAsync(Items(context.Stock.Where(lot => lot.Location == location)).OrderBy(item => item.ProductCode), cancellationToken);

    public Task<IReadOnlyList<StockItem>> StockOfAsync(string productCode, CancellationToken cancellationToken = default) =>
        // ce expiră întâi (fără dată la urmă), apoi cea mai veche marfă
        ItemsAsync(
            Items(context.Stock.Where(lot => lot.ProductCode == productCode))
                .OrderBy(item => item.Expires == null).ThenBy(item => item.Expires).ThenBy(item => item.Since).ThenBy(item => item.Location),
            cancellationToken);

    public async Task<IReadOnlyList<StockLot>> LotsAsync(CancellationToken cancellationToken = default) =>
        [.. (await Fefo(context.Stock).ToListAsync(cancellationToken).ConfigureAwait(false)).OrderBy(row => row.ProductCode, StringComparer.Ordinal).ThenBy(row => row.Location, StringComparer.Ordinal).Select(ToLot)];

    public async Task<IReadOnlyList<StockLot>> LotsOfAsync(string productCode, CancellationToken cancellationToken = default) =>
        [.. (await Fefo(context.Stock.Where(lot => lot.ProductCode == productCode)).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(ToLot)];

    public Task RecordAsync(StockMove move, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                // o recepție aduce un lot nou, de acum, cu lotul mișcării; altfel marfa pleacă de undeva, cu loturile ei
                IReadOnlyList<Lot> lots = move.From is { } from
                    ? await TakeAsync(from, move, cancellationToken).ConfigureAwait(false)
                    : [new Lot(move.At, move.Batch, move.Expires, move.Quantity)];
                if (move.To is { } to)
                {
                    await PutAsync(to, move, lots, cancellationToken).ConfigureAwait(false);
                }
                // în registru, câte un rând pe lot
                foreach (var group in lots.GroupBy(lot => (lot.Batch, lot.Expires)))
                {
                    context.StockMoves.Add(StockMoveRow.From(move with { Quantity = group.Sum(lot => lot.Quantity), Batch = group.Key.Batch, Expires = group.Key.Expires }));
                }
            },
            cancellationToken);

    /// <summary>Loturile în ordinea în care pleacă: ce expiră întâi (fără dată la urmă), apoi cea mai veche marfă.</summary>
    private static IQueryable<StockRow> Fefo(IQueryable<StockRow> lots) =>
        lots.OrderBy(lot => lot.Expires == null).ThenBy(lot => lot.Expires).ThenBy(lot => lot.Since).ThenBy(lot => lot.Location).ThenBy(lot => lot.Batch);

    private static StockLot ToLot(StockRow row) => new(row.Location, row.ProductCode, row.ProductName, row.Unit, row.Batch, row.Expires, row.Quantity, row.Since);

    public Task<bool> HasReceiptAsync(string reference, string productCode, CancellationToken cancellationToken = default)
    {
        var receipt = MoveKind.Receipt.Value;

        return context.StockMoves.AnyAsync(move => move.Kind == receipt && move.Reference == reference && move.ProductCode == productCode, cancellationToken);
    }

    public Task<IReadOnlyList<StockMove>> ReceiptsBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        var receipt = MoveKind.Receipt.Value;

        return MovesAsync(
            context.StockMoves
                .Where(move => move.Kind == receipt && move.At > from && move.At <= to)
                .OrderBy(move => move.At)
                .ThenBy(move => move.Id),
            cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> PicksFromAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        var pick = MoveKind.Pick.Value;

        return await context.StockMoves
            .Where(move => move.Kind == pick && move.At >= from && move.At <= to && move.FromLocation != null)
            .GroupBy(move => move.FromLocation!)
            .Select(location => new { Location = location.Key, Count = location.Count() })
            .ToDictionaryAsync(row => row.Location, row => row.Count, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<IReadOnlyList<StockMove>> MovesOnAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        var (start, end) = RomanianClock.Day(day);

        return MovesAsync(
            context.StockMoves
                .Where(move => move.At >= start && move.At < end)
                .OrderByDescending(move => move.At)
                .ThenByDescending(move => move.Id),
            cancellationToken);
    }

    private static async Task<IReadOnlyList<StockMove>> MovesAsync(IQueryable<StockMoveRow> moves, CancellationToken cancellationToken) =>
        // un fel de mișcare pe care aplicația n-o cunoaște: lăsat deoparte
        [.. (await moves.ToListAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.ToMove()).OfType<StockMove>()];

    /// <summary>
    /// Loturile adunate în bază pe locație și produs: cantitatea lor, ora celui mai vechi și numele
    /// și unitatea celui mai nou (cum le știe acum ERP-ul).
    /// </summary>
    private static IQueryable<Item> Items(IQueryable<StockRow> lots) =>
        lots.GroupBy(lot => new { lot.Location, lot.ProductCode }).Select(item => new Item
        {
            Location = item.Key.Location,
            ProductCode = item.Key.ProductCode,
            ProductName = item.OrderByDescending(lot => lot.Since).Select(lot => lot.ProductName).First(),
            Unit = item.OrderByDescending(lot => lot.Since).Select(lot => lot.Unit).First(),
            Quantity = item.Sum(lot => lot.Quantity),
            Since = item.Min(lot => lot.Since),
            Expires = item.Min(lot => lot.Expires),
        });

    private static async Task<IReadOnlyList<StockItem>> ItemsAsync(IQueryable<Item> items, CancellationToken cancellationToken) =>
        [.. (await items.ToListAsync(cancellationToken).ConfigureAwait(false)).Select(item => new StockItem(item.Location, item.ProductCode, item.ProductName, item.Unit, item.Quantity, item.Since, item.Expires))];

    /// <summary>
    /// Scoate cantitatea mișcării din locație, în ordinea regulii de rotație a mișcării (implicit FEFO;
    /// o mișcare cu lot, doar din lotul ei; cu FreshOn, doar marfă neexpirată), și dă înapoi loturile:
    /// cât s-a luat din fiecare, cu ora, numărul și data lui. Un lot golit dispare. Ce ar lăsa locația
    /// pe minus e refuzat: nu se scoate ce nu e.
    /// </summary>
    private async Task<List<Lot>> TakeAsync(string location, StockMove move, CancellationToken cancellationToken)
    {
        var query = context.Stock.AsTracking().Where(lot => lot.Location == location && lot.ProductCode == move.ProductCode);
        if (move.HasLot)
        {
            query = query.Where(lot => lot.Batch == move.Batch && lot.Expires == move.Expires);
        }
        // ordinea, din regula de rotație (în domeniu); la egalitate, ca înainte
        var rows = move.InOrder(await Fefo(query).ToListAsync(cancellationToken).ConfigureAwait(false), row => new LotFacts(row.Expires, row.Since, row.Batch)).ToList();
        var usable = move.FreshOn is { } today ? [.. rows.Where(row => !Lots.IsExpired(row.Expires, today))] : rows;
        var available = usable.Sum(row => row.Quantity);
        if (available < move.Quantity)
        {
            var what = move.HasLot ? $" din {Lots.Title(move.Batch, move.Expires)}" : usable.Count < rows.Count ? " neexpirate" : "";
            throw new InvalidStockMoveException(
                $"Pe {location} sunt doar {RomanianFormat.Quantity(available)} {move.Unit} de {move.ProductName}{what}: nu se pot scoate {RomanianFormat.Quantity(move.Quantity)}.");
        }

        var taken = new List<Lot>();
        var need = move.Quantity;
        foreach (var row in usable)
        {
            if (need <= 0)
            {
                break;
            }
            var take = Math.Min(need, row.Quantity);
            if (take == row.Quantity)
            {
                context.Stock.Remove(row);
            }
            else
            {
                row.Quantity -= take;
            }
            taken.Add(new Lot(row.Since, row.Batch, row.Expires, take));
            need -= take;
        }
        await SaveStockAsync(location, move, cancellationToken).ConfigureAwait(false);

        return taken;
    }

    /// <summary>Pune loturile în locație, fiecare cu ora, numărul și data lui: lângă un lot la fel se adună.</summary>
    private async Task PutAsync(string location, StockMove move, IReadOnlyList<Lot> lots, CancellationToken cancellationToken)
    {
        foreach (var (since, batch, expires, quantity) in lots.Where(lot => lot.Quantity > 0))
        {
            var present = await context.Stock.AsTracking()
                .FirstOrDefaultAsync(lot => lot.Location == location && lot.ProductCode == move.ProductCode && lot.Since == since && lot.Batch == batch && lot.Expires == expires, cancellationToken)
                .ConfigureAwait(false);
            if (present is null)
            {
                context.Stock.Add(new StockRow
                {
                    Location = location,
                    ProductCode = move.ProductCode,
                    ProductName = move.ProductName,
                    Unit = move.Unit,
                    Quantity = quantity,
                    Since = since,
                    Batch = batch,
                    Expires = expires,
                });
            }
            else
            {
                // numele și unitatea, cum le știe acum ERP-ul
                present.Quantity += quantity;
                present.ProductName = move.ProductName;
                present.Unit = move.Unit;
            }
        }
        await SaveStockAsync(location, move, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Salvează loturile schimbate; unul schimbat de altcineva între citire și salvare oprește mișcarea.</summary>
    private async Task SaveStockAsync(string location, StockMove move, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException changed)
        {
            throw new ConcurrentChangeException($"Stocul de {move.ProductName} din {location} s-a schimbat între timp. Încearcă din nou.", changed);
        }
    }

    /// <summary>Marfa unui lot luată dintr-o locație: ora recepției ei, numărul lotului, data expirării și cât.</summary>
    private readonly record struct Lot(DateTimeOffset Since, string Batch, DateOnly? Expires, decimal Quantity);

    /// <summary>Un produs dintr-o locație, adunat din loturile lui (<see cref="Items"/>).</summary>
    private sealed class Item
    {
        public required string Location { get; init; }

        public required string ProductCode { get; init; }

        public required string ProductName { get; init; }

        public required string Unit { get; init; }

        public decimal Quantity { get; init; }

        public DateTimeOffset Since { get; init; }

        public DateOnly? Expires { get; init; }
    }
}
