using Logistics.Domain.Warehouse.Products;

namespace Logistics.Tests.Support.InMemory;

/// <summary>Fișele produselor în memorie, ca în bază (<c>DbProductRepository</c>): una pe cod.</summary>
public sealed class InMemoryProducts : IProductRepository
{
    private readonly SortedDictionary<string, ProductSheet> saved = new(StringComparer.Ordinal);

    public Task<ProductSheet?> FindAsync(string code, CancellationToken cancellationToken = default) =>
        Task.FromResult(saved.GetValueOrDefault(code));

    public Task<IReadOnlyDictionary<string, ProductSheet>> ManyAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, ProductSheet>>(codes.Distinct(StringComparer.Ordinal).Where(saved.ContainsKey).ToDictionary(code => code, code => saved[code], StringComparer.Ordinal));

    public Task<IReadOnlyList<ProductSheet>> AllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ProductSheet>>([.. saved.Values]);

    public Task SaveAsync(IReadOnlyList<ProductSheet> sheets, CancellationToken cancellationToken = default)
    {
        foreach (var sheet in sheets)
        {
            saved[sheet.Code] = sheet;
        }

        return Task.CompletedTask;
    }
}
