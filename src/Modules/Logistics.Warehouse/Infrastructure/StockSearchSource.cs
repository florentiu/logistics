using System.Net;
using Logistics.Kernel;
using Logistics.Platform.Search;
using Logistics.Warehouse.Domain;

namespace Logistics.Warehouse.Infrastructure;

/// <summary>
/// Stocul, în căutarea aplicației: produsele după cod sau denumire (cu totalul și locațiile lor)
/// și locațiile după cod. Codul scris de la început vine primul.
/// </summary>
public sealed class StockSearchSource(IWarehouseRepository warehouse) : ISearchSource
{
    public string Title => "Stoc";

    public async Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default)
    {
        var needle = AppSearch.Normalize(query);
        var products = new OrderedDictionary<string, Product>();
        foreach (var item in await warehouse.StockAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!AppSearch.Normalize($"{item.ProductCode} {item.ProductName}").Contains(needle, StringComparison.Ordinal))
            {
                continue;
            }
            if (!products.TryGetValue(item.ProductCode, out var product))
            {
                products[item.ProductCode] = product = new Product(item.ProductName, item.Unit);
            }
            product.Total += item.Quantity;
            product.Places.Add(item.Location is Location.ReceivingCode or Location.DispatchCode ? Location.TitleOf(item.Location).ToLowerInvariant() : item.Location);
        }

        List<SearchHit> hits =
        [
            .. products.Select(p => new SearchHit(
                Title: p.Key,
                Url: $"warehouse?q={WebUtility.UrlEncode(p.Key)}",
                Detail: $"{p.Value.Name} · {string.Join(", ", p.Value.Places.Take(4))}{(p.Value.Places.Count > 4 ? " …" : "")}",
                Hint: $"{RomanianFormat.Quantity(p.Value.Total)} {p.Value.Unit}")),
        ];
        foreach (var location in await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false))
        {
            if (location.IsRack && AppSearch.Normalize(location.Code).StartsWith(needle, StringComparison.Ordinal))
            {
                hits.Add(new SearchHit(location.Code, $"warehouse/locations?q={WebUtility.UrlEncode(location.Code)}", "Locație", location.IsBlocked ? "blocată" : ""));
            }
        }

        // codul care începe cu textul căutat, înaintea celorlalte (stabil, ca usort)
        return [.. hits.OrderByDescending(h => AppSearch.Normalize(h.Title).StartsWith(needle, StringComparison.Ordinal)).Take(limit)];
    }

    // un produs găsit: totalul din toate locațiile și locațiile lui
    private sealed class Product(string name, string unit)
    {
        public string Name { get; } = name;

        public string Unit { get; } = unit;

        public decimal Total { get; set; }

        public List<string> Places { get; } = [];
    }
}
