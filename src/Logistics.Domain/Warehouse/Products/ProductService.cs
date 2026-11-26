using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Rotation;

namespace Logistics.Domain.Warehouse.Products;

/// <summary>Un produs pe pagina Produse: fișa lui (sau, fără ea, denumirea și unitatea din stoc) și cât e în stoc.</summary>
public sealed record ProductEntry(ProductSheet Sheet, decimal InStock, bool HasSheet);

/// <summary>Ce a făcut un import de fișe: câte produse noi și câte schimbate.</summary>
public sealed record ProductImport(int Added, int Updated);

/// <summary>
/// Fișele produselor (<see cref="ProductSheet"/>): una câte una, din pagina Produse, sau multe
/// deodată, din CSV (<see cref="ProductCsv"/>). Denumirea și unitatea, dacă lipsesc, vin din fișa
/// de dinainte sau din stoc. Fiecare salvare intră în istoric.
/// </summary>
public sealed class ProductService(
    IProductRepository products,
    IWarehouseRepository warehouse,
    IUnitOfWork unitOfWork,
    HistoryLog history,
    TimeProvider clock,
    ICurrentUser user)
{
    /// <summary>Fișa unui produs; fără ea, ce se știe din stoc (denumirea, unitatea); null dacă nu e nici în stoc.</summary>
    public async Task<ProductSheet?> FindAsync(string code, CancellationToken cancellationToken = default)
    {
        var key = code.Trim();
        if (await products.FindAsync(key, cancellationToken).ConfigureAwait(false) is { } sheet)
        {
            return sheet;
        }

        return await warehouse.StockOfAsync(key, cancellationToken).ConfigureAwait(false) is [var item, ..]
            ? new ProductSheet(item.ProductCode, item.ProductName, item.Unit)
            : null;
    }

    /// <summary>Produsele cu fișă și cele din stoc fără fișă, în ordinea codurilor, cu cât e din fiecare în stoc.</summary>
    public async Task<IReadOnlyList<ProductEntry>> AllAsync(CancellationToken cancellationToken = default)
    {
        var sheets = (await products.AllAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(sheet => sheet.Code, StringComparer.Ordinal);
        var stock = (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false)).GroupBy(item => item.ProductCode, StringComparer.Ordinal).ToDictionary(group => group.Key, StringComparer.Ordinal);

        return
        [
            .. sheets.Keys.Union(stock.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(code =>
            {
                var inStock = stock.TryGetValue(code, out var items) ? items.Sum(item => item.Quantity) : 0;
                return sheets.TryGetValue(code, out var sheet)
                    ? new ProductEntry(sheet, inStock, true)
                    : new ProductEntry(new ProductSheet(code, items!.First().ProductName, items!.First().Unit), inStock, false);
            }),
        ];
    }

    /// <summary>Salvează fișa unui produs (nouă sau peste cea de dinainte).</summary>
    public Task<ProductSheet> SaveAsync(ProductSheet sent, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var known = await FindAsync(sent.Code, cancellationToken).ConfigureAwait(false);
                var sheet = Stamp(sent with
                {
                    Code = sent.Code.Trim(),
                    Name = Text(sent.Name) ?? known?.Name ?? "",
                    Unit = (Text(sent.Unit) ?? known?.Unit ?? "").ToUpperInvariant(),
                    Rotation = StockRotation.Find(sent.Rotation)?.Key ?? Text(sent.Rotation),
                });
                if (sheet.Problems() is { Count: > 0 } problems)
                {
                    throw new InvalidProductException(string.Join(" ", problems), problems);
                }
                await products.SaveAsync([sheet], cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.ProductUpdated, sheet.Code, new JsonObject
                {
                    ["name"] = sheet.Name,
                    ["summary"] = Summary(sheet),
                }, cancellationToken).ConfigureAwait(false);

                return sheet;
            },
            cancellationToken);

    /// <summary>
    /// Importul din CSV: toate rândurile sau niciunul. Peste o fișă existentă, ce e dat în rând
    /// înlocuiește, o celulă goală lasă ce era.
    /// </summary>
    public Task<ProductImport> ImportAsync(string csv, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var (rows, errors) = ProductCsv.Read(csv);
                if (errors.Count > 0)
                {
                    throw new InvalidProductException("Importul nu s-a făcut: " + errors[0], errors);
                }
                if (rows.Count == 0)
                {
                    throw new InvalidProductException("Fișierul nu are niciun produs sub antet.");
                }

                var codes = rows.Select(row => row.Code).ToList();
                var existing = await products.ManyAsync(codes, cancellationToken).ConfigureAwait(false);
                var stock = (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false))
                    .GroupBy(item => item.ProductCode, StringComparer.Ordinal)
                    .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
                List<ProductSheet> sheets = [];
                List<string> problems = [];
                foreach (var row in rows)
                {
                    var before = existing.GetValueOrDefault(row.Code);
                    var inStock = stock.GetValueOrDefault(row.Code);
                    var sheet = Stamp(new ProductSheet(
                        row.Code,
                        row.Name ?? before?.Name ?? inStock?.ProductName ?? "",
                        row.Unit ?? before?.Unit ?? inStock?.Unit ?? "",
                        row.PalletLength ?? before?.PalletLength,
                        row.PalletWidth ?? before?.PalletWidth,
                        row.PalletHeight ?? before?.PalletHeight,
                        row.PalletWeight ?? before?.PalletWeight,
                        row.PerPallet ?? before?.PerPallet,
                        Rotation: row.Rotation is null ? before?.Rotation : row.Rotation.Length == 0 ? null : row.Rotation,
                        Stackable: row.Stackable ?? before?.Stackable));
                    if (sheet.Problems() is { Count: > 0 } wrong)
                    {
                        problems.Add($"Rândul {row.Line} ({row.Code}): {string.Join(" ", wrong)}");
                        if (problems.Count >= 20)
                        {
                            break;
                        }
                        continue;
                    }
                    sheets.Add(sheet);
                }
                if (problems.Count > 0)
                {
                    throw new InvalidProductException("Importul nu s-a făcut: " + problems[0], problems);
                }

                await products.SaveAsync(sheets, cancellationToken).ConfigureAwait(false);
                var added = sheets.Count(sheet => !existing.ContainsKey(sheet.Code));
                await history.RecordAsync(HistoryAction.ProductsImported, $"{RomanianFormat.Count(sheets.Count)} produse", new JsonObject
                {
                    ["count"] = sheets.Count,
                    ["added"] = added,
                }, cancellationToken).ConfigureAwait(false);

                return new ProductImport(added, sheets.Count - added);
            },
            cancellationToken);

    /// <summary>„Palet 1.200 × 800 × 1.400 mm · 520 kg · 40 pe palet · se stivuiește”, ce se știe din fișă.</summary>
    public static string Summary(ProductSheet sheet)
    {
        List<string> parts = [];
        if (sheet.SizeText is { } size)
        {
            parts.Add($"Palet {size}");
        }
        if (sheet.PalletWeight is { } weight)
        {
            parts.Add($"{RomanianFormat.Quantity(weight)} kg");
        }
        if (sheet.PerPallet is { } per)
        {
            parts.Add($"{RomanianFormat.Count(per)} pe palet");
        }
        if (sheet.Stackable is { } stackable)
        {
            parts.Add(stackable ? "se stivuiește" : "nu se stivuiește");
        }
        if (sheet.RotationRule is { } rule)
        {
            parts.Add(rule.Title);
        }

        return parts.Count > 0 ? string.Join(" · ", parts) : "fără măsuri";
    }

    private ProductSheet Stamp(ProductSheet sheet) => sheet with { UpdatedAt = clock.GetLocalNow(), UpdatedBy = user.Actor.Name };

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
