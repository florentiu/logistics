using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;

namespace Logistics.Tests.Support.InMemory;

/// <summary>
/// Depozitul în memorie, cu același stoc pe loturi ca în bază (<c>DbWarehouseRepository</c>):
/// marfa își păstrează ora recepției când se mută, iar dintr-o locație pleacă întâi cea mai veche.
/// </summary>
public sealed class InMemoryWarehouse : IWarehouseRepository
{
    private readonly Dictionary<string, Location> locations = [];

    /// <summary>Loturile: marfa unui produs dintr-o locație, intrată în depozit la aceeași oră (Since).</summary>
    private readonly List<StockItem> lots = [];

    private readonly List<StockMove> moves = [];

    private readonly List<IReadOnlyCollection<string>> locks = [];

    private readonly List<IReadOnlyCollection<string>> locationLocks = [];

    /// <summary>
    /// Ce produse a ținut pe loc fiecare pas, în ordine. În memorie nu așteaptă nimeni (testele
    /// rulează pe un singur fir); așteptarea adevărată se testează pe PostgreSQL.
    /// </summary>
    public IReadOnlyList<IReadOnlyCollection<string>> Locks => locks;

    /// <summary>Ce locații a ținut pe loc fiecare pas, în ordine.</summary>
    public IReadOnlyList<IReadOnlyCollection<string>> LocationLocks => locationLocks;

    public Task<IReadOnlyList<Location>> LocationsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Location>>(
        [
            .. locations.Values
                .OrderBy(l => !l.IsRack)
                .ThenBy(l => l.Row, StringComparer.Ordinal)
                .ThenBy(l => l.Column)
                .ThenBy(l => l.Level),
        ]);

    public Task<Location?> LocationAsync(string code, CancellationToken cancellationToken = default) =>
        Task.FromResult(locations.GetValueOrDefault(code));

    public Task SaveLocationAsync(Location location, CancellationToken cancellationToken = default)
    {
        locations[location.Code] = location;

        return Task.CompletedTask;
    }

    public Task AddLocationsAsync(IReadOnlyList<Location> locations, CancellationToken cancellationToken = default)
    {
        foreach (var location in locations)
        {
            if (!this.locations.TryAdd(location.Code, location))
            {
                throw new InvalidOperationException($"Locația {location.Code} există deja (în bază: cheie duplicată).");
            }
        }

        return Task.CompletedTask;
    }

    public Task RemoveLocationsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default)
    {
        foreach (var code in codes)
        {
            locations.Remove(code);
        }

        return Task.CompletedTask;
    }

    public Task LockLocationsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default)
    {
        locationLocks.Add([.. codes]);

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StockItem>> StockAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockItem>>([.. Sorted()]);

    public Task<IReadOnlyList<StockItem>> StockAtAsync(string location, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockItem>>([.. Sorted().Where(i => i.Location == location)]);

    public Task<IReadOnlyList<StockItem>> StockOfAsync(string productCode, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockItem>>(
        [
            .. Items().Where(i => i.ProductCode == productCode).OrderBy(i => i.Since).ThenBy(i => i.Location, StringComparer.Ordinal),
        ]);

    /// <summary>
    /// Ca în bază: din From pleacă întâi loturile cele mai vechi și ajung în To cu ora lor; ce ar
    /// lăsa From negativ e refuzat, fără să se schimbe ceva.
    /// </summary>
    public Task RecordAsync(StockMove move, CancellationToken cancellationToken = default)
    {
        var taken = move.From is { } from ? Take(from, move) : [(move.At, move.Quantity)];
        if (move.To is { } to)
        {
            foreach (var (since, quantity) in taken)
            {
                Put(to, move, since, quantity);
            }
        }
        moves.Add(move);

        return Task.CompletedTask;
    }

    public Task LockAsync(IReadOnlyCollection<string> productCodes, CancellationToken cancellationToken = default)
    {
        locks.Add([.. productCodes]);

        return Task.CompletedTask;
    }

    public Task<bool> HasReceiptAsync(string reference, string productCode, CancellationToken cancellationToken = default) =>
        Task.FromResult(moves.Any(m => m.Kind == MoveKind.Receipt && m.Reference == reference && m.ProductCode == productCode));

    public Task<IReadOnlyList<StockMove>> ReceiptsBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockMove>>([.. moves.Where(m => m.Kind == MoveKind.Receipt && m.At > from && m.At <= to).OrderBy(m => m.At)]);

    public Task<IReadOnlyDictionary<string, int>> PicksFromAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, int>>(moves
            .Where(m => m.Kind == MoveKind.Pick && m.At >= from && m.At <= to && m.From is not null)
            .GroupBy(m => m.From!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal));

    public Task<IReadOnlyList<StockMove>> MovesOnAsync(DateOnly day, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockMove>>([.. moves.Where(m => DateOnly.FromDateTime(m.At.DateTime) == day).Reverse()]);

    private IEnumerable<StockItem> Sorted() =>
        Items().OrderBy(i => i.ProductCode, StringComparer.Ordinal).ThenBy(i => i.Location, StringComparer.Ordinal);

    /// <summary>Loturile adunate pe locație și produs: ora celui mai vechi, numele și unitatea celui mai nou.</summary>
    private IEnumerable<StockItem> Items() =>
        lots.GroupBy(l => (l.Location, l.ProductCode)).Select(group =>
        {
            var newest = group.MaxBy(l => l.Since)!;

            return new StockItem(group.Key.Location, group.Key.ProductCode, newest.ProductName, newest.Unit, group.Sum(l => l.Quantity), group.Min(l => l.Since));
        });

    private List<(DateTimeOffset Since, decimal Quantity)> Take(string location, StockMove move)
    {
        var here = lots.Where(l => l.Location == location && l.ProductCode == move.ProductCode).OrderBy(l => l.Since).ToList();
        var available = here.Sum(l => l.Quantity);
        if (available < move.Quantity)
        {
            throw new InvalidStockMoveException($"Pe {location} sunt doar {RomanianFormat.Quantity(available)} {move.Unit} de {move.ProductName}: nu se pot scoate {RomanianFormat.Quantity(move.Quantity)}.");
        }

        var taken = new List<(DateTimeOffset Since, decimal Quantity)>();
        var need = move.Quantity;
        foreach (var lot in here)
        {
            if (need <= 0)
            {
                break;
            }
            var take = Math.Min(need, lot.Quantity);
            lots.Remove(lot);
            if (take < lot.Quantity)
            {
                lots.Add(lot with { Quantity = lot.Quantity - take });
            }
            taken.Add((lot.Since, take));
            need -= take;
        }

        return taken;
    }

    private void Put(string location, StockMove move, DateTimeOffset since, decimal quantity)
    {
        if (quantity <= 0)
        {
            return;
        }
        var same = lots.FindIndex(l => l.Location == location && l.ProductCode == move.ProductCode && l.Since == since);
        var lot = new StockItem(location, move.ProductCode, move.ProductName, move.Unit, same < 0 ? quantity : lots[same].Quantity + quantity, since);
        if (same < 0)
        {
            lots.Add(lot);
        }
        else
        {
            lots[same] = lot;
        }
    }
}
