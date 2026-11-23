using Logistics.Domain.History;

namespace Logistics.Tests.Support.InMemory;

public sealed class InMemoryHistory : IHistoryRepository
{
    private readonly List<Entry> entries = [];

    /// <summary>Tot istoricul, în ordinea acțiunilor.</summary>
    public IReadOnlyList<Entry> All => entries;

    public Task AddAsync(Entry entry, CancellationToken cancellationToken = default)
    {
        entries.Add(entry);

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Entry>> BetweenAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var text = (search ?? "").Trim();
        IReadOnlyList<Entry> found =
        [
            .. entries
                .Where(e => e.At >= from && e.At < to && (text.Length == 0 || e.Subject.Contains(text, StringComparison.OrdinalIgnoreCase)))
                .Reverse(), // cele mai noi întâi
        ];

        return Task.FromResult(found);
    }
}
