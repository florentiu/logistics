using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Harta locațiilor: ce s-a căutat, câte locații sunt blocate (oricare, nu doar rafturile), rafturile pe rânduri și,
/// la căutare, rafturile găsite.
/// </summary>
public sealed record LocationsResponse(string Query, int Blocked, IReadOnlyList<RackRowEntry> Rows, IReadOnlyList<LocationCell> Results);

/// <summary>
/// Un rând de rafturi: numele, felul lui din configurația publicată (cheia și cum se spune; null: fără configurație),
/// coloanele (numerele lor, în ordinea locațiilor) și nivelurile, de sus în jos.
/// </summary>
public sealed record RackRowEntry(string Name, string? Type, string? TypeTitle, IReadOnlyList<int> Columns, IReadOnlyList<RackLevelEntry> Levels);

/// <summary>
/// Un nivel al rândului: locațiile lui, în ordinea coloanelor. O coloană fără nivelul acesta nu are locație aici.
/// </summary>
public sealed record RackLevelEntry(int Level, IReadOnlyList<LocationCell> Cells);

/// <summary>
/// O locație de pe hartă: codul, coloana, starea (liberă, ocupată, plină, peste capacitate, blocată) și culoarea ei,
/// motivul blocării (null: neblocată), ocuparea (null: goală sau fără loc pe configurație), produsele cu loturile lor,
/// produsul de arătat pe card (la căutare, cel găsit; null: goală) și dacă are marfă expirată.
/// </summary>
public sealed record LocationCell(string Code, int Column, string State, string Tone, string? Blocked, LocationFillEntry? Fill, IReadOnlyList<LocationProduct> Products, string? Preview, bool Expired)
{
    public static LocationCell Of(Location location, IReadOnlyList<StockItem> stock, IReadOnlyList<StockLot> lots, LocationFill? fill, LocationSearch search, DateOnly today)
    {
        var occupied = stock.Count > 0;
        var (state, tone) = location.IsBlocked ? ("Blocată", "danger")
            : fill?.IsOver == true ? ("Peste capacitate", "danger")
            : fill?.IsFull == true ? ("Plină", "warning")
            : occupied ? ("Ocupată", "accent")
            : ("Liberă", "");

        return new LocationCell(
            location.Code,
            location.Column,
            state,
            tone,
            location.BlockedReason,
            fill is null ? null : new LocationFillEntry(fill.Describe(), fill.Ratio, fill.Percent, fill.IsFull, fill.IsOver),
            [.. stock.Select(item => LocationProduct.Of(item, lots, today))],
            search.Preview(stock)?.ProductCode,
            lots.Any(lot => lot.IsExpired(today)));
    }
}

/// <summary>
/// Cât e ocupată o locație, după fișele produselor: pentru om („75% ocupat · 2 paleți din 2 · …”), ca raport (1 = plină;
/// null: nu se știe), în procente și dacă e plină sau peste ce ia.
/// </summary>
public sealed record LocationFillEntry(string? Text, double? Ratio, int? Percent, bool Full, bool Over);

/// <summary>Un produs dintr-o locație: codul, numele, cât e (de aici pleacă „Mută”), unitatea și loturile.</summary>
public sealed record LocationProduct(string Code, string Name, decimal Quantity, string Unit, IReadOnlyList<LocationLot> Lots)
{
    public static LocationProduct Of(StockItem item, IEnumerable<StockLot> lots, DateOnly today) => new(
        item.ProductCode,
        item.ProductName,
        Quantities.Normalized(item.Quantity),
        item.Unit,
        // doar cele cu număr sau dată: marfa fără lot n-are ce arăta
        [.. lots.Where(lot => lot.ProductCode == item.ProductCode && (lot.Batch.Length > 0 || lot.Expires is not null)).Select(lot => LocationLot.Of(lot, today))]);
}

/// <summary>Un lot din locație: cum se scrie („lot L-1 · exp. 12.03.2027”), cât e și starea („expired”, „soon” sau gol).</summary>
public sealed record LocationLot(string Title, decimal Quantity, string State)
{
    public static LocationLot Of(StockLot lot, DateOnly today) => new(
        Lots.Title(lot.Batch, lot.Expires),
        Quantities.Normalized(lot.Quantity),
        Lots.IsExpired(lot.Expires, today) ? "expired" : Lots.IsSoon(lot.Expires, today) ? "soon" : "");
}

/// <summary>
/// Depozitul în 3D: ce s-a căutat; configurația desenată (cea publicată sau, fără ea, cea de pornire, din locațiile
/// de acum) și versiunea ei (null: cea de pornire); fiecare raft, cu ce e în el și clasa lui; rafturile care nu sunt
/// pe configurație; câte produse sunt în recepție și la expediere; codurile găsite de căutare (null: fără căutare);
/// de câte ori s-a cules din fiecare locație în ultimele <c>ActivityDays</c> zile.
/// </summary>
public sealed record WarehouseSceneResponse(
    string Query,
    WarehouseLayout Layout,
    int? Version,
    IReadOnlyList<SceneLocation> Locations,
    IReadOnlyList<string> Outside,
    SceneAreas Areas,
    IReadOnlyList<string>? Matches,
    IReadOnlyDictionary<string, int> Activity,
    int ActivityDays);

/// <summary>
/// Un raft în 3D: ce arată harta despre el și clasa de marfă după care se colorează (a mărfii, după regulile claselor;
/// fără marfă de vreo clasă, a rândului sau a nivelului; null: niciuna).
/// </summary>
public sealed record SceneLocation(LocationCell Cell, string? Class);

/// <summary>Câte produse sunt în zona de recepție și în cea de expediere.</summary>
public sealed record SceneAreas(int Receiving, int Dispatch);

/// <summary>Etichetele locațiilor de tipărit, în ordinea codurilor (rafturile, apoi zonele).</summary>
public sealed record LocationLabelsResponse(IReadOnlyList<LocationLabelEntry> Labels);

/// <summary>
/// Eticheta unei locații: codul (doar el e în QR), cum se spune pentru om („Recepție”), unde e (null la zone: recepția,
/// expedierea), codul QR ca SVG și clasa de marfă a rândului (null: orice marfă), cu culoarea ei și dacă o primește
/// doar pe ea.
/// </summary>
public sealed record LocationLabelEntry(string Code, string Title, LabelPlace? Place, string Qr, string? ClassName, string? ClassColor, bool Exclusive)
{
    public static LocationLabelEntry From(LocationLabel label) => new(
        label.Code,
        label.Title,
        label.IsRack ? new LabelPlace(label.Row, label.Column, label.Level, label.ColumnWord) : null,
        label.Qr,
        label.ClassName,
        label.ClassColor,
        label.Exclusive);
}

/// <summary>Unde e un raft: rândul, coloana, nivelul și cum se spune coloanei („coloana”; la stivuirea la sol, „locul”).</summary>
public sealed record LabelPlace(string Row, int Column, int Level, string ColumnWord);

/// <summary>Plăcuțele rândurilor, de pus la capătul lor, în ordinea rândurilor.</summary>
public sealed record RowSignsResponse(IReadOnlyList<RowSignEntry> Signs);

/// <summary>Plăcuța unui rând: rândul, prima și ultima coloană, câte niveluri și câte locații are și clasa de marfă.</summary>
public sealed record RowSignEntry(string Row, int FirstColumn, int LastColumn, int Levels, int Locations, string? ClassName, string? ClassColor)
{
    public static RowSignEntry From(RowSign sign) => new(sign.Row, sign.FirstColumn, sign.LastColumn, sign.Levels, sign.Locations, sign.ClassName, sign.ClassColor);
}
