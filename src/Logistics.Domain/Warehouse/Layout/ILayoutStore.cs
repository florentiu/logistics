namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// Unde se păstrează configurația depozitului: ciorna (una, cu o revizie care crește la fiecare
/// salvare) și versiunile publicate (1, 2, 3 …, păstrate toate). Implementarea e în
/// <c>Infrastructure/</c> (<c>DbLayoutStore</c>, tabela warehouse_layouts).
/// </summary>
public interface ILayoutStore
{
    /// <summary>Ciorna; null dacă nu s-a salvat niciuna.</summary>
    Task<LayoutDraft?> DraftAsync(CancellationToken cancellationToken = default);

    /// <summary>Salvează ciorna peste revizia citită (0: încă nu e ciornă) și o întoarce cu revizia următoare.</summary>
    /// <exception cref="Shared.ConcurrentChangeException">
    /// Ciorna din bază nu mai e la revizia dată: altcineva a salvat-o între timp. Nu se salvează nimic.
    /// </exception>
    Task<LayoutDraft> SaveDraftAsync(WarehouseLayout layout, int revision, string savedBy, DateTimeOffset at, CancellationToken cancellationToken = default);

    /// <summary>Ultima versiune publicată; null dacă nu s-a publicat niciuna.</summary>
    Task<LayoutVersion?> PublishedAsync(CancellationToken cancellationToken = default);

    Task<LayoutVersion?> VersionAsync(int number, CancellationToken cancellationToken = default);

    /// <summary>Versiunile publicate, cea mai nouă întâi, fără documente.</summary>
    Task<IReadOnlyList<LayoutVersionInfo>> VersionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Publică documentul ca versiunea următoare.</summary>
    Task<LayoutVersion> PublishAsync(WarehouseLayout layout, int locations, string publishedBy, DateTimeOffset at, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ține pe loc configurația până la sfârșitul unității de lucru: o singură publicare odată.
    /// </summary>
    Task HoldAsync(CancellationToken cancellationToken = default);
}

/// <summary>Ciorna configurației: documentul, revizia (0 = nesalvată încă), când și cine a salvat-o.</summary>
public sealed record LayoutDraft(WarehouseLayout Layout, int Revision, DateTimeOffset? SavedAt, string SavedBy);

/// <summary>O versiune publicată, fără document: numărul, când, cine și câte locații de raft a avut.</summary>
public sealed record LayoutVersionInfo(int Number, DateTimeOffset PublishedAt, string PublishedBy, int Locations);

/// <summary>O versiune publicată, cu documentul ei.</summary>
public sealed record LayoutVersion(int Number, WarehouseLayout Layout, DateTimeOffset PublishedAt, string PublishedBy, int Locations)
{
    public LayoutVersionInfo Info => new(Number, PublishedAt, PublishedBy, Locations);
}
