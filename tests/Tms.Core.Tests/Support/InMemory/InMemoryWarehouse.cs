using Tms.Shared;
using Tms.Warehouse;

namespace Tms.Tests.Support.InMemory;

public sealed class InMemoryWarehouse : IWarehouseRepository
{
    private readonly Dictionary<string, Location> locations = [];

    /// <summary>(locație, produs) → stoc.</summary>
    private readonly Dictionary<(string Location, string Product), StockItem> stock = [];

    private readonly List<StockMove> moves = [];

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

    public Task<IReadOnlyList<StockItem>> StockAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockItem>>([.. Sorted()]);

    public Task<IReadOnlyList<StockItem>> StockAtAsync(string location, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockItem>>([.. Sorted().Where(i => i.Location == location)]);

    public Task<IReadOnlyList<StockItem>> StockOfAsync(string productCode, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockItem>>(
        [
            .. stock.Values.Where(i => i.ProductCode == productCode).OrderBy(i => i.Since).ThenBy(i => i.Location, StringComparer.Ordinal),
        ]);

    public Task RecordAsync(StockMove move, CancellationToken cancellationToken = default)
    {
        if (move.From is not null)
        {
            Change(move.From, move, -move.Quantity);
        }
        if (move.To is not null)
        {
            Change(move.To, move, move.Quantity);
        }
        moves.Add(move);

        return Task.CompletedTask;
    }

    public Task<bool> HasReceiptAsync(string reference, string productCode, CancellationToken cancellationToken = default) =>
        Task.FromResult(moves.Any(m => m.Kind == MoveKind.Receipt && m.Reference == reference && m.ProductCode == productCode));

    public Task<IReadOnlyList<StockMove>> ReceiptsBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockMove>>([.. moves.Where(m => m.Kind == MoveKind.Receipt && m.At > from && m.At <= to).OrderBy(m => m.At)]);

    public Task<IReadOnlyList<StockMove>> MovesOnAsync(DateOnly day, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StockMove>>([.. moves.Where(m => DateOnly.FromDateTime(m.At.DateTime) == day).Reverse()]);

    private IEnumerable<StockItem> Sorted() =>
        stock.Values.OrderBy(i => i.ProductCode, StringComparer.Ordinal).ThenBy(i => i.Location, StringComparer.Ordinal);

    private void Change(string location, StockMove move, double delta)
    {
        var key = (location, move.ProductCode);
        var quantity = (stock.TryGetValue(key, out var item) ? item.Quantity : 0.0) + delta;
        if (quantity <= 0.0005)
        {
            stock.Remove(key);
            return;
        }
        stock[key] = new StockItem(location, move.ProductCode, move.ProductName, move.Unit, Rounding.Round(quantity, 3), move.At);
    }
}
