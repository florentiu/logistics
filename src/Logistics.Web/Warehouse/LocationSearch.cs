using Logistics.Domain.Warehouse;
using Logistics.Web.Search;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Căutarea locațiilor (harta din Locații și etichetele): după codul raftului sau după un produs din el (codul sau
/// numele), fără diacritice și fără să conteze literele mari.
/// </summary>
/// <param name="query">Ce s-a scris (gol: nu se caută).</param>
/// <param name="stock">Stocul, după locație.</param>
public sealed class LocationSearch(string query, ILookup<string, StockItem> stock)
{
    private readonly string needle = AppSearch.Normalize(query);

    public bool IsSearching => needle.Length > 0;

    /// <summary>Rafturile care se potrivesc, în ordinea primită (recepția și expedierea nu).</summary>
    public IReadOnlyList<Location> Racks(IEnumerable<Location> locations) => [.. locations.Where(location => location.IsRack && Matches(location))];

    /// <summary>Produsul de arătat pe cardul locației: la căutare, primul care se potrivește; altfel primul.</summary>
    public StockItem? Preview(IEnumerable<StockItem> items) =>
        (IsSearching ? items.FirstOrDefault(MatchesProduct) : null) ?? items.FirstOrDefault();

    private bool Matches(Location location) =>
        AppSearch.Normalize(location.Code).Contains(needle, StringComparison.Ordinal) || stock[location.Code].Any(MatchesProduct);

    private bool MatchesProduct(StockItem item) =>
        AppSearch.Normalize($"{item.ProductCode} {item.ProductName}").Contains(needle, StringComparison.Ordinal);
}
