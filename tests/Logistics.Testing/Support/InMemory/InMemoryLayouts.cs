using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Layout;

namespace Logistics.Tests.Support.InMemory;

/// <summary>
/// Configurațiile depozitului în memorie, ca în bază (<c>DbLayoutStore</c>): o ciornă cu revizie
/// (o salvare peste o revizie veche e refuzată) și versiunile publicate, păstrate toate. Documentele
/// trec prin JSON, ca în bază: ce iese e ce s-ar citi înapoi.
/// </summary>
public sealed class InMemoryLayouts : ILayoutStore
{
    private readonly List<LayoutVersion> versions = [];

    private (string Json, int Revision, DateTimeOffset At, string By)? draft;

    /// <summary>De câte ori s-a ținut pe loc configurația (o dată pe publicare).</summary>
    public int Holds { get; private set; }

    public Task<LayoutDraft?> DraftAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(draft is { } saved ? new LayoutDraft(Read(saved.Json), saved.Revision, saved.At, saved.By) : null);

    public Task<LayoutDraft> SaveDraftAsync(WarehouseLayout layout, int revision, string savedBy, DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        if ((draft?.Revision ?? 0) != revision)
        {
            throw new ConcurrentChangeException("Configurația a fost salvată între timp de altcineva.");
        }
        draft = (layout.ToJson(), revision + 1, at, savedBy);

        return Task.FromResult(new LayoutDraft(Read(draft.Value.Json), revision + 1, at, savedBy));
    }

    public Task<LayoutVersion?> PublishedAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(versions.Count == 0 ? null : versions[^1]);

    public Task<LayoutVersion?> VersionAsync(int number, CancellationToken cancellationToken = default) =>
        Task.FromResult(versions.FirstOrDefault(version => version.Number == number));

    public Task<IReadOnlyList<LayoutVersionInfo>> VersionsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<LayoutVersionInfo>>([.. versions.Select(version => version.Info).Reverse()]);

    public Task<LayoutVersion> PublishAsync(WarehouseLayout layout, int locations, string publishedBy, DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        var version = new LayoutVersion(versions.Count + 1, Read(layout.ToJson()), at, publishedBy, locations);
        versions.Add(version);

        return Task.FromResult(version);
    }

    public Task HoldAsync(CancellationToken cancellationToken = default)
    {
        Holds++;

        return Task.CompletedTask;
    }

    private static WarehouseLayout Read(string json) => DocumentJson.Read<WarehouseLayout>(json);
}
