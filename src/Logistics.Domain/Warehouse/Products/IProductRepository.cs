namespace Logistics.Domain.Warehouse.Products;

/// <summary>Fișele produselor (tabela product_sheets), după cod.</summary>
public interface IProductRepository
{
    Task<ProductSheet?> FindAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Fișele produselor date (cele care au fișă), după cod.</summary>
    Task<IReadOnlyDictionary<string, ProductSheet>> ManyAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default);

    /// <summary>Toate fișele, în ordinea codurilor.</summary>
    Task<IReadOnlyList<ProductSheet>> AllAsync(CancellationToken cancellationToken = default);

    /// <summary>Salvează fișele (noi sau peste cele existente, după cod).</summary>
    Task SaveAsync(IReadOnlyList<ProductSheet> sheets, CancellationToken cancellationToken = default);
}
