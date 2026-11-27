using System.Text.Json;
using Logistics.Domain.Orders;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Counts;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Domain.Warehouse.Products;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Web.Search;
using Logistics.Web.Shell;

namespace Logistics.Web.Warehouse;

/// <summary>Pagina Depozitare: ce așteaptă în recepție, raftul sugerat și rafturile în care se poate pune.</summary>
/// <param name="Items">Ce așteaptă în zona de recepție, după căutare, cel mai vechi întâi: rândurile paginii.</param>
/// <param name="Places">Cod produs → raftul sugerat și cât încape pe el (null: niciun loc), pentru rândurile paginii.</param>
/// <param name="Racks">Rafturile neblocate.</param>
/// <param name="Total">Numărul de produse de depozitat înainte de filtrare.</param>
/// <param name="Query">Căutare după cod sau denumire.</param>
/// <param name="Pager">Paginarea produselor găsite.</param>
public sealed record PutawayPage(IReadOnlyList<StockItem> Items, IReadOnlyDictionary<string, Placement?> Places, IReadOnlyList<Location> Racks, int Total, string Query, Pager Pager)
{
    /// <summary>Raftul sugerat pentru un produs și cât încape pe el, dacă nu încape tot (null: încape tot sau nu se știe).</summary>
    public (string? Code, decimal? Room) PlaceOf(StockItem item) => Places.GetValueOrDefault(item.ProductCode) is { } place
        ? (place.Location.Code, place.Room is { } room && room < item.Quantity ? room : null)
        : (null, null);
}

/// <summary>
/// Pagina Produse: fișele (și produsele din stoc fără fișă), filtrate după cod sau denumire și,
/// dacă se cere, doar cele fără măsuri, pe pagini.
/// </summary>
/// <param name="Products">Produsele paginii.</param>
/// <param name="Total">Câte produse sunt, fără filtre.</param>
/// <param name="Missing">Câte produse nu au măsuri.</param>
/// <param name="Query">Ce s-a căutat.</param>
/// <param name="OnlyMissing">Doar cele fără măsuri?</param>
/// <param name="Pager">Paginarea produselor găsite.</param>
public sealed record ProductsPage(IReadOnlyList<ProductEntry> Products, int Total, int Missing, string Query, bool OnlyMissing, Pager Pager)
{
    /// <summary>Regula de rotație a produselor fără una pe fișă (din Setări).</summary>
    public RotationRule Default { get; init; } = StockRotation.Default;

    /// <summary>Regulile de rotație, de ales în fișă (JSON: cheia, numele, ce fac).</summary>
    public static string RotationsJson => Settings.SettingsController.Rotations().ToJsonString();

    /// <summary>Regula unui produs, pentru tabel: a fișei, altfel cea implicită (și dacă e implicită).</summary>
    public (RotationRule Rule, bool Own) RotationOf(ProductSheet sheet) => sheet.RotationRule is { } own ? (own, true) : (Default, false);

    /// <summary>Produsele găsite, pe pagina din adresa cererii.</summary>
    public static ProductsPage Of(IReadOnlyList<ProductEntry> all, string query, bool onlyMissing, HttpRequest request)
    {
        var needle = AppSearch.Normalize(query);
        IReadOnlyList<ProductEntry> found =
        [
            .. all.Where(entry => (!onlyMissing || !entry.Sheet.IsUseful)
                && (needle.Length == 0 || AppSearch.Normalize($"{entry.Sheet.Code} {entry.Sheet.Name}").Contains(needle, StringComparison.Ordinal))),
        ];
        var pager = Pager.For(request, found.Count);

        return new ProductsPage(pager.OnPage(found), all.Count, all.Count(entry => !entry.Sheet.IsUseful), query, onlyMissing, pager);
    }

    /// <summary>Fișa ca JSON, pentru fereastra de editare.</summary>
    public static string Json(ProductSheet sheet) => ProductsApiController.Json(sheet).ToJsonString();
}

/// <summary>Pagina Culegere.</summary>
/// <param name="Pending">Comenzile recente fără listă de culegere.</param>
/// <param name="Open">Listele de cules, cele mai vechi întâi.</param>
/// <param name="Picked">Culese, așteaptă încărcarea, în ordinea culegerii.</param>
/// <param name="Refill">Listele cu lipsuri care se pot completa acum din stoc.</param>
/// <param name="Plan">Configurația publicată: ordinea locațiilor pe drumul prin culoare.</param>
public sealed record PickingPage(IReadOnlyList<Order> Pending, IReadOnlyList<Pick> Open, IReadOnlyList<Pick> Picked, IReadOnlyList<int> Refill, LayoutPlan Plan)
{
    /// <summary>
    /// Rândurile listei în ordinea culegerii (<see cref="PickLines.InOrder"/>), fiecare cu poziția
    /// lui din listă: după ea se trimite cât s-a cules.
    /// </summary>
    public IReadOnlyList<(PickLine Line, int Index)> Route(Pick pick) => PickLines.InOrder(pick, Plan);

    /// <summary>Rândurile listei, pe drum, pentru fereastra „Culeasă” (<c>data-lines</c>, JSON), cu poziția fiecăruia în listă.</summary>
    public string LinesJson(Pick pick) =>
        JsonSerializer.Serialize(Route(pick).Select(entry => new
        {
            index = entry.Index,
            sku = entry.Line.Sku,
            name = entry.Line.Name,
            unit = entry.Line.Unit,
            quantity = entry.Line.Quantity,
            location = entry.Line.Location,
        }));
}

/// <summary>Ordinea în care se culeg rândurile unei liste.</summary>
public static class PickLines
{
    /// <summary>
    /// Rândurile listei în ordinea culegerii, fiecare cu poziția lui din listă: a traseului ales în
    /// simulare (<see cref="Pick.Routed"/>), altfel a drumului prin culoare
    /// (<see cref="LayoutPlan.RouteIndex"/>; fără configurație, a codurilor raftului). Lipsurile la urmă.
    /// </summary>
    public static IReadOnlyList<(PickLine Line, int Index)> InOrder(Pick pick, LayoutPlan plan)
    {
        var lines = pick.Lines.Select((line, index) => (line, index)).OrderBy(entry => entry.line.Location is null ? 1 : 0);

        return pick.Routed
            ? [.. lines.ThenBy(entry => entry.index)]
            : [.. lines
                .ThenBy(entry => entry.line.Location is { } code ? plan.RouteIndex(code) : int.MaxValue)
                .ThenBy(entry => entry.line.Location, StringComparer.Ordinal)
                .ThenBy(entry => entry.index)];
    }
}

/// <summary>Un rând de rafturi: coloanele, fiecare cu nivelurile ei.</summary>
public sealed class RackRow(string name)
{
    private readonly OrderedDictionary<int, OrderedDictionary<int, Location>> columns = [];

    public string Name { get; } = name;

    public int ColumnCount => columns.Count;

    /// <summary>Nivelurile, de sus în jos, inclusiv cele prezente doar în unele coloane.</summary>
    public IReadOnlyList<int> Levels => [.. columns.Values.SelectMany(levels => levels.Keys).Distinct().OrderDescending()];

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

/// <summary>Stocul unui raft și produsul afișat pe card.</summary>
/// <summary>
/// Pagina etichetelor de locație, de printat: etichetele (sau plăcuțele rândurilor), formatul și
/// adresa aceleiași selecții în celelalte formate.
/// </summary>
/// <param name="Labels">Etichetele, în ordinea codurilor (gol la plăcuțe).</param>
/// <param name="Signs">Plăcuțele rândurilor (doar în formatul „rows”).</param>
/// <param name="Format">„a4” (24 pe foaie, 70 × 37 mm), „roll” (100 × 50 mm, una pe pagină) sau „rows”.</param>
/// <param name="Path">Adresa paginii, fără query.</param>
/// <param name="Query">Selecția (codes, rows, q), fără format.</param>
public sealed record LocationLabelsPage(IReadOnlyList<LocationLabel> Labels, IReadOnlyList<RowSign> Signs, string Format, string Path, IReadOnlyList<KeyValuePair<string, string?>> Query)
{
    /// <summary>Câte etichete încap pe o pagină A4 (3 coloane × 8 rânduri).</summary>
    public const int PerSheet = 24;

    public static LocationLabelsPage Of(IReadOnlyList<LocationLabel> labels, string format, HttpRequest request) =>
        new(labels, [], format, (request.PathBase + request.Path).ToString(), Selection(request));

    public static LocationLabelsPage ForRows(IReadOnlyList<RowSign> signs, HttpRequest request) =>
        new([], signs, "rows", (request.PathBase + request.Path).ToString(), Selection(request));

    public int Count => Format == "rows" ? Signs.Count : Labels.Count;

    /// <summary>Paginile de printat: câte 24 (A4) sau câte una (rolă).</summary>
    public IEnumerable<IReadOnlyList<LocationLabel>> Pages => Format == "a4" ? Labels.Chunk(PerSheet) : Labels.Select(l => (IReadOnlyList<LocationLabel>)[l]);

    /// <summary>Aceeași selecție, în alt format.</summary>
    public string FormatLink(string format) => Path + QueryString.Create([.. Query, KeyValuePair.Create("format", (string?)format)]);

    /// <summary>Ce alege locațiile din adresă (formatul nu).</summary>
    private static readonly string[] SelectionKeys = ["codes", "rows", "q"];

    private static List<KeyValuePair<string, string?>> Selection(HttpRequest request) =>
        [.. SelectionKeys.Where(key => !string.IsNullOrWhiteSpace(request.Query[key])).Select(key => KeyValuePair.Create(key, (string?)request.Query[key].ToString()))];
}

/// <summary>Un rând de rafturi, de ales pentru un inventar: câte rafturi are și câte sunt deja la inventar.</summary>
public sealed record CountRow(string Row, int Racks, int Counting);

/// <summary>Pagina Inventar: inventarele în lucru, ultimele închise sau anulate și rândurile pentru unul nou.</summary>
public sealed record CountsPage(IReadOnlyList<StockCount> Open, IReadOnlyList<StockCount> Recent, IReadOnlyList<CountRow> Rows)
{
    public static CountsPage Of(IReadOnlyList<StockCount> open, IReadOnlyList<StockCount> recent, IReadOnlyList<Location> locations) =>
        new(open, recent, [
            .. locations.Where(l => l.IsRack).GroupBy(l => l.Row, StringComparer.Ordinal)
                .Select(row => new CountRow(row.Key, row.Count(), row.Count(StockCount.Holds))),
        ]);

    /// <summary>Rândurile, ca JSON pentru fereastra „Inventar nou”.</summary>
    public string RowsJson => JsonSerializer.Serialize(Rows.Select(row => new { row = row.Row, racks = row.Racks, counting = row.Counting }));
}

/// <summary>Foaia unui inventar: inventarul și JSON-ul lui (<see cref="CountJson.Count"/>).</summary>
public sealed record CountSheetPage(StockCount Count, string Json);

/// <summary>Pagina Configurație: dacă omul o poate schimba și starea editorului (<see cref="LayoutJson.StateAsync"/>), ca JSON.</summary>
public sealed record LayoutPage(bool CanEdit, string State);

public sealed record RackCell(Location Location, IReadOnlyList<StockItem> Stock, StockItem? Preview, LocationFill? Fill = null, IReadOnlyList<StockLot>? Lots = null, DateOnly Today = default)
{
    /// <summary>Loturile unui produs din locație, ca JSON pentru fereastra raftului.</summary>
    public System.Text.Json.Nodes.JsonArray LotsOf(string productCode) => LotJson.Of((Lots ?? []).Where(lot => lot.ProductCode == productCode), Today);

    /// <summary>Are marfă expirată?</summary>
    public bool HasExpired => (Lots ?? []).Any(lot => lot.IsExpired(Today));
}

/// <summary>Pagina Locații: rafturile pe rânduri, ce e în fiecare, câte sunt blocate și ce se potrivește cu căutarea.</summary>
public sealed class LocationsPage
{
    private readonly IReadOnlyDictionary<string, List<StockItem>> stock;
    private readonly string needle;

    private LocationsPage(IReadOnlyList<RackRow> rows, IReadOnlyList<Location> racks, IReadOnlyDictionary<string, List<StockItem>> stock, int blocked, string query)
    {
        Rows = rows;
        this.stock = stock;
        Blocked = blocked;
        Query = query;
        needle = AppSearch.Normalize(query);
        Results = IsSearching ? [.. racks.Where(Matches)] : [];
    }

    public IReadOnlyList<RackRow> Rows { get; }

    /// <summary>JSON-ul vederii 3D (<see cref="LocationsScene"/>); null = harta rafturilor.</summary>
    public string? Scene { get; private init; }

    public bool IsScene => Scene is not null;

    /// <summary>Câte locații sunt blocate (oricare, nu doar rafturile).</summary>
    public int Blocked { get; }

    public string Query { get; }

    public bool IsSearching => needle.Length > 0;

    public IReadOnlyList<Location> Results { get; private init; }

    /// <summary>Rafturile din configurația publicată, după rând (felul lor, pe hartă); gol fără configurație.</summary>
    public IReadOnlyDictionary<string, Rack> Racks { get; private init; } = new Dictionary<string, Rack>();

    /// <summary>Cât e ocupată fiecare locație cu marfă (după fișele produselor și configurația publicată).</summary>
    public IReadOnlyDictionary<string, LocationFill> Fills { get; private init; } = new Dictionary<string, LocationFill>();

    /// <summary>Câte locații sunt pline sau peste ce iau.</summary>
    public int Full => Fills.Values.Count(fill => fill.IsFull);

    /// <summary>Loturile, după locație (pentru fereastra raftului).</summary>
    public ILookup<string, StockLot> Lots { get; private init; } = Array.Empty<StockLot>().ToLookup(lot => lot.Location);

    /// <summary>Ziua de azi (marfa expirată sau care expiră curând).</summary>
    public DateOnly Today { get; private init; }

    /// <summary>Aceeași pagină, cu loturile (numărul și data expirării) din fiecare locație.</summary>
    public LocationsPage WithLots(IReadOnlyList<StockLot> lots, DateOnly today) => new(Rows, [], stock, Blocked, Query)
    {
        Results = Results,
        Racks = Racks,
        Fills = Fills,
        Scene = Scene,
        Lots = lots.ToLookup(lot => lot.Location, StringComparer.Ordinal),
        Today = today,
    };

    public Rack? RackOf(string row) => Racks.GetValueOrDefault(row);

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
        var racks = locations.Where(l => l.IsRack).ToList();
        foreach (var location in racks)
        {
            if (!rows.TryGetValue(location.Row, out var row))
            {
                rows[location.Row] = row = new RackRow(location.Row);
            }
            row.Add(location);
        }

        return new LocationsPage([.. rows.Values], racks, byLocation, locations.Count(l => l.IsBlocked), query);
    }

    /// <summary>Aceeași pagină, cu rafturile din configurația publicată (felul fiecărui rând).</summary>
    public LocationsPage WithLayout(WarehouseLayout? layout, IReadOnlyDictionary<string, LocationFill>? fills = null) => layout is null ? this : new(Rows, [], stock, Blocked, Query)
    {
        Results = Results,
        Racks = layout.Racks.GroupBy(rack => rack.Row, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal),
        Fills = fills ?? new Dictionary<string, LocationFill>(),
    };

    /// <summary>Aceeași pagină, în 3D: configurația depozitului, cu stocul și rezultatele căutării pe ea.</summary>
    public LocationsPage In3d(WarehouseLayout layout, int? version, IReadOnlyList<Location> locations, IReadOnlyList<StockItem> stock, IReadOnlyDictionary<string, int> activity, IReadOnlyDictionary<string, LocationFill>? fills = null, PickSimulation? picking = null) => new(Rows, [], this.stock, Blocked, Query)
    {
        Results = this.Results,
        Racks = Racks,
        Fills = Fills,
        Lots = Lots,
        Today = Today,
        Scene = LocationsScene.Json(layout, version, locations, stock, IsSearching ? this.Results : null, activity, fills, Lots, Today, picking),
    };

    public RackCell CellFor(Location location)
    {
        if (!stock.TryGetValue(location.Code, out var items))
        {
            return new RackCell(location, [], null);
        }

        var preview = IsSearching ? items.Find(MatchesProduct) : null;
        return new RackCell(location, items, preview ?? items[0], Fills.GetValueOrDefault(location.Code), [.. Lots[location.Code]], Today);
    }

    private bool Matches(Location location) =>
        AppSearch.Normalize(location.Code).Contains(needle, StringComparison.Ordinal)
        || (stock.TryGetValue(location.Code, out var items) && items.Exists(MatchesProduct));

    private bool MatchesProduct(StockItem item) =>
        AppSearch.Normalize($"{item.ProductCode} {item.ProductName}").Contains(needle, StringComparison.Ordinal);
}
