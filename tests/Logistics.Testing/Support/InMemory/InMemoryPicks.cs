using Logistics.Warehouse.Domain;

namespace Logistics.Tests.Support.InMemory;

public sealed class InMemoryPicks : IPickRepository
{
    /// <summary>Id → listă, în ordinea în care s-au făcut.</summary>
    private readonly OrderedDictionary<int, Pick> picks = [];

    public Task<Pick?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult(picks.GetValueOrDefault(id));

    public Task<Pick?> ForOrderAsync(string orderNumber, CancellationToken cancellationToken = default) =>
        Task.FromResult(picks.Values.FirstOrDefault(p => p.OrderNumber == orderNumber));

    public Task<IReadOnlyDictionary<string, Pick>> ForOrdersAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default)
    {
        var found = new OrderedDictionary<string, Pick>();
        foreach (var pick in picks.Values.Where(p => orderNumbers.Contains(p.OrderNumber)))
        {
            found[pick.OrderNumber] = pick;
        }

        return Task.FromResult<IReadOnlyDictionary<string, Pick>>(found);
    }

    public Task<IReadOnlyList<Pick>> WithStatusAsync(PickStatus status, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Pick>>([.. WithStatus(status)]);

    public Task<IReadOnlyDictionary<(string Location, string Sku), decimal>> ReservedAsync(CancellationToken cancellationToken = default)
    {
        var reserved = new OrderedDictionary<(string Location, string Sku), decimal>();
        foreach (var line in WithStatus(PickStatus.Open).SelectMany(p => p.Lines).Where(l => !l.IsMissing))
        {
            var key = (line.Location!, line.Sku);
            reserved[key] = reserved.GetValueOrDefault(key) + line.Quantity;
        }

        return Task.FromResult<IReadOnlyDictionary<(string Location, string Sku), decimal>>(reserved);
    }

    /// <summary>Ca în bază: versiunea următoare, iar peste o versiune veche, refuz.</summary>
    public Task<Pick> SaveAsync(Pick pick, CancellationToken cancellationToken = default)
    {
        if (pick.Id is { } id && (!picks.TryGetValue(id, out var stored) || stored.Version != pick.Version))
        {
            throw pick.ChangedMeanwhile();
        }
        var saved = pick with { Id = pick.Id ?? picks.Count + 1, Version = pick.Version + 1 };
        picks[saved.Id!.Value] = saved;

        return Task.FromResult(saved);
    }

    /// <summary>De cules după când s-au făcut, la expediere după când s-au cules, încărcate după când s-au încărcat.</summary>
    private IEnumerable<Pick> WithStatus(PickStatus status) =>
        picks.Values
            .Where(p => p.Status == status)
            .OrderBy(p => status switch
            {
                PickStatus.Open => p.CreatedAt,
                PickStatus.Picked => p.PickedAt,
                _ => p.LoadedAt,
            })
            .ThenBy(p => p.Id);
}
