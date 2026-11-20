using System.Globalization;
using System.Text.Json;
using Tms.Orders;
using Tms.Warehouse;
using Tms.Web.Search;

namespace Tms.Web.Modules.Warehouse.Http;

/// <summary>Un produs din pagina Stoc.</summary>
/// <param name="Code">Codul produsului.</param>
/// <param name="Name">Denumirea.</param>
/// <param name="Unit">Unitatea de măsură.</param>
/// <param name="Total">Tot ce e în depozit.</param>
/// <param name="Receiving">Cât așteaptă în zona de recepție.</param>
/// <param name="Dispatch">Cât e cules și așteaptă încărcarea, în zona de expediere.</param>
/// <param name="Racks">Raft → cantitate, în ordinea locațiilor.</param>
public sealed record StockProduct(string Code, string Name, string Unit, double Total, double Receiving, double Dispatch, IReadOnlyDictionary<string, double> Racks);

/// <summary>Pagina Stoc: produsele, după căutare.</summary>
/// <param name="Products">Produsele care se potrivesc cu căutarea.</param>
/// <param name="Total">Câte produse are stocul, fără căutare.</param>
/// <param name="Query">Ce s-a căutat.</param>
public sealed record StockPage(IReadOnlyList<StockProduct> Products, int Total, string Query)
{
    /// <summary>Stocul adunat pe produse, în ordinea stocului; căutarea e după cod, denumire sau raft, fără diacritice.</summary>
    public static StockPage Of(IReadOnlyList<StockItem> stock, string query)
    {
        // un produs are cel mult un rând pe locație (cheia unică din bază)
        IReadOnlyList<StockProduct> products =
        [
            .. stock.GroupBy(i => i.ProductCode).Select(items => new StockProduct(
                items.Key,
                items.First().ProductName,
                items.First().Unit,
                items.Sum(i => i.Quantity),
                items.Where(i => i.Location == Location.ReceivingCode).Sum(i => i.Quantity),
                items.Where(i => i.Location == Location.DispatchCode).Sum(i => i.Quantity),
                new OrderedDictionary<string, double>(items
                    .Where(i => i.Location is not (Location.ReceivingCode or Location.DispatchCode))
                    .Select(i => KeyValuePair.Create(i.Location, i.Quantity))))),
        ];

        var needle = AppSearch.Normalize(query);
        IReadOnlyList<StockProduct> shown =
        [
            .. products.Where(p => needle.Length == 0
                || AppSearch.Normalize($"{p.Code} {p.Name} {string.Join(' ', p.Racks.Keys)}").Contains(needle, StringComparison.Ordinal)),
        ];

        return new StockPage(shown, products.Count, query);
    }
}

/// <summary>Pagina Depozitare: ce așteaptă în recepție, raftul sugerat și rafturile în care se poate pune.</summary>
/// <param name="Items">Ce așteaptă în zona de recepție, cel mai vechi întâi.</param>
/// <param name="Suggestions">Cod produs → raftul sugerat (null: niciun loc).</param>
/// <param name="Racks">Rafturile neblocate.</param>
public sealed record PutawayPage(IReadOnlyList<StockItem> Items, IReadOnlyDictionary<string, string?> Suggestions, IReadOnlyList<Location> Racks);

/// <summary>Pagina Culegere.</summary>
/// <param name="Pending">Comenzile recente fără listă de culegere.</param>
/// <param name="Open">Listele de cules, cele mai vechi întâi.</param>
/// <param name="Picked">Culese, așteaptă încărcarea, în ordinea culegerii.</param>
/// <param name="Refill">Listele cu lipsuri care se pot completa acum din stoc.</param>
public sealed record PickingPage(IReadOnlyList<Order> Pending, IReadOnlyList<Pick> Open, IReadOnlyList<Pick> Picked, IReadOnlyList<int> Refill)
{
    /// <summary>Rândurile listei, pentru fereastra „Culeasă” (<c>data-lines</c>, ca <c>json_encode</c> din PHP).</summary>
    public static string LinesJson(Pick pick) =>
        JsonSerializer.Serialize(pick.Lines.Select(l => new { sku = l.Sku, name = l.Name, unit = l.Unit, quantity = l.Quantity, location = l.Location }));
}

/// <summary>Un rând de rafturi: coloanele, fiecare cu nivelurile ei.</summary>
public sealed class RackRow(string name)
{
    private readonly OrderedDictionary<int, OrderedDictionary<int, Location>> columns = [];

    public string Name { get; } = name;

    public int ColumnCount => columns.Count;

    /// <summary>Nivelurile, de sus în jos, după prima coloană (ca în Blade).</summary>
    public IReadOnlyList<int> Levels => [.. columns.GetAt(0).Value.Keys.Reverse()];

    /// <summary>Raftul de pe nivelul dat, din fiecare coloană (null: coloana n-are nivelul).</summary>
    public IEnumerable<Location?> At(int level) => columns.Values.Select(levels => levels.GetValueOrDefault(level));

    internal void Add(Location location)
    {
        if (!columns.TryGetValue(location.Column, out var levels))
        {
            columns[location.Column] = levels = [];
        }
        levels[location.Level] = location;
    }
}

/// <summary>Pagina Locații: rafturile pe rânduri, ce e în fiecare, câte sunt blocate și ce se potrivește cu căutarea.</summary>
public sealed class LocationsPage
{
    private readonly IReadOnlyDictionary<string, List<StockItem>> stock;
    private readonly string needle;

    private LocationsPage(IReadOnlyList<RackRow> rows, IReadOnlyDictionary<string, List<StockItem>> stock, int blocked, string query)
    {
        Rows = rows;
        this.stock = stock;
        Blocked = blocked;
        Query = query;
        needle = AppSearch.Normalize(query);
    }

    public IReadOnlyList<RackRow> Rows { get; }

    /// <summary>Câte locații sunt blocate (oricare, nu doar rafturile).</summary>
    public int Blocked { get; }

    public string Query { get; }

    public static LocationsPage Of(IReadOnlyList<Location> locations, IReadOnlyList<StockItem> stock, string query)
    {
        var byLocation = new Dictionary<string, List<StockItem>>();
        foreach (var item in stock)
        {
            if (!byLocation.TryGetValue(item.Location, out var items))
            {
                byLocation[item.Location] = items = [];
            }
            items.Add(item);
        }
        var rows = new OrderedDictionary<string, RackRow>();
        foreach (var location in locations.Where(l => l.IsRack))
        {
            if (!rows.TryGetValue(location.Row, out var row))
            {
                rows[location.Row] = row = new RackRow(location.Row);
            }
            row.Add(location);
        }

        return new LocationsPage([.. rows.Values], byLocation, locations.Count(l => l.IsBlocked), query);
    }

    /// <summary>Ce e în locație.</summary>
    public IReadOnlyList<StockItem> In(Location location) => stock.TryGetValue(location.Code, out var items) ? items : [];

    /// <summary>Se potrivește locația (codul ei sau un produs din ea) cu căutarea?</summary>
    public bool Matches(Location location) =>
        needle.Length > 0 && (AppSearch.Normalize(location.Code).Contains(needle, StringComparison.Ordinal)
            || In(location).Any(i => AppSearch.Normalize($"{i.ProductCode} {i.ProductName}").Contains(needle, StringComparison.Ordinal)));

    /// <summary>Ce spune locația la trecerea cu mouse-ul: codul, de ce e blocată, ce e în ea.</summary>
    public string TitleOf(Location location)
    {
        var items = In(location);
        var blocked = location.IsBlocked ? $" · blocată: {location.BlockedReason}" : "";
        var what = items.Count > 0 ? " · " + string.Join(", ", items.Select(i => $"{i.ProductName} {Tms.Shared.Quantity.Format(i.Quantity)} {i.Unit}")) : "";

        return location.Code + blocked + what;
    }
}

/// <summary>Pagina Mișcări: registrul de stoc al zilei, cele mai noi întâi.</summary>
public sealed record MovesPage(IReadOnlyList<StockMove> Moves, DateOnly Date)
{
    public string Day => Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
