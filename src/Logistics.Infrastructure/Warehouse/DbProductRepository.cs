using Logistics.Domain.Warehouse.Products;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>Fișele produselor (product_sheets).</summary>
internal sealed class DbProductRepository(LogisticsDbContext context) : IProductRepository
{
    public async Task<ProductSheet?> FindAsync(string code, CancellationToken cancellationToken = default) =>
        (await context.ProductSheets.FirstOrDefaultAsync(row => row.Code == code, cancellationToken).ConfigureAwait(false))?.ToSheet();

    public async Task<IReadOnlyDictionary<string, ProductSheet>> ManyAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default)
    {
        if (codes.Count == 0)
        {
            return new Dictionary<string, ProductSheet>();
        }
        var wanted = codes.Distinct(StringComparer.Ordinal).ToList();
        var rows = await context.ProductSheets.Where(row => wanted.Contains(row.Code)).ToListAsync(cancellationToken).ConfigureAwait(false);

        return rows.ToDictionary(row => row.Code, row => row.ToSheet(), StringComparer.Ordinal);
    }

    public async Task<IReadOnlyList<ProductSheet>> AllAsync(CancellationToken cancellationToken = default) =>
        [.. (await context.ProductSheets.OrderBy(row => row.Code).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.ToSheet())];

    public Task SaveAsync(IReadOnlyList<ProductSheet> sheets, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                var codes = sheets.Select(sheet => sheet.Code).ToList();
                // rândurile care se schimbă se citesc urmărite (contextul citește implicit fără)
                var rows = await context.ProductSheets.AsTracking().Where(row => codes.Contains(row.Code)).ToDictionaryAsync(row => row.Code, StringComparer.Ordinal, cancellationToken).ConfigureAwait(false);
                foreach (var sheet in sheets)
                {
                    if (rows.TryGetValue(sheet.Code, out var row))
                    {
                        row.Update(sheet);
                    }
                    else
                    {
                        context.ProductSheets.Add(ProductSheetRow.From(sheet));
                    }
                }
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
}
