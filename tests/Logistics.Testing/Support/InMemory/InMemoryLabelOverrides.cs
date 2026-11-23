using Logistics.Domain.Labels;

namespace Logistics.Tests.Support.InMemory;

public sealed class InMemoryLabelOverrides : ILabelOverrideRepository
{
    private readonly OrderedDictionary<string, CorrectedFields> rows = [];

    public Task<IReadOnlyDictionary<string, CorrectedFields>> FindAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, CorrectedFields>>(new OrderedDictionary<string, CorrectedFields>(rows.Where(r => keys.Contains(r.Key))));

    public Task InsertAsync(string key, CorrectedFields fields, DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        rows[key] = fields;

        return Task.CompletedTask;
    }

    public Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default)
    {
        foreach (var key in keys)
        {
            rows.Remove(key);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> KeysAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>([.. rows.Keys.Order(StringComparer.Ordinal)]);
}
