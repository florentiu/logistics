using Logistics.Domain.Labels;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Labels;

/// <summary>Corecturile foilor, în tabela label_overrides (câmpurile ca document json).</summary>
internal sealed class DbLabelOverrideRepository(LogisticsDbContext context) : ILabelOverrideRepository
{
    public async Task<IReadOnlyDictionary<string, CorrectedFields>> FindAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default)
    {
        var wanted = keys.ToList();
        var rows = await context.LabelOverrides.Where(label => wanted.Contains(label.Key)).OrderBy(label => label.Key).ToListAsync(cancellationToken).ConfigureAwait(false);

        var found = new OrderedDictionary<string, CorrectedFields>();
        foreach (var row in rows)
        {
            found[row.Key] = row.ToFields();
        }

        return found;
    }

    public async Task InsertAsync(string key, CorrectedFields fields, DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        context.LabelOverrides.Add(LabelOverrideRow.From(key, fields, at));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default)
    {
        var wanted = keys.ToList();

        return context.LabelOverrides.Where(label => wanted.Contains(label.Key)).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> KeysAsync(CancellationToken cancellationToken = default) =>
        await context.LabelOverrides.OrderBy(label => label.Key).Select(label => label.Key).ToListAsync(cancellationToken).ConfigureAwait(false);
}
