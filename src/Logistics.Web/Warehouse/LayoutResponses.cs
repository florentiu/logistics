using System.Text.Json;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Layout;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Ce vede editorul Configurației: ciorna (sau, fără ea, versiunea publicată ori configurația de pornire), ultima
/// versiune publicată, dacă ciorna diferă de ea (sau nu s-a publicat nimic), ce oprește publicarea, cum s-ar schimba
/// locațiile și dacă omul o poate schimba.
/// </summary>
public sealed record LayoutStateResponse(
    LayoutDraft Draft,
    LayoutVersionInfo? Published,
    bool Changed,
    IReadOnlyList<LayoutIssueEntry> Issues,
    LayoutChangeEntry Change,
    bool CanEdit)
{
    public static async Task<LayoutStateResponse> ReadAsync(LayoutService layouts, bool canEdit, CancellationToken cancellationToken)
    {
        var draft = await layouts.DraftAsync(cancellationToken).ConfigureAwait(false);
        var published = await layouts.PublishedAsync(cancellationToken).ConfigureAwait(false);
        var preview = await layouts.PreviewAsync(draft.Layout, cancellationToken).ConfigureAwait(false);

        return new LayoutStateResponse(
            draft,
            published?.Info,
            published is null || published.Layout.ToJson() != draft.Layout.ToJson(),
            LayoutIssueEntry.From(preview.Issues),
            LayoutChangeEntry.From(preview.Change),
            canEdit);
    }
}

/// <summary>Ciorna salvată (cu revizia nouă) și ce oprește încă publicarea ei.</summary>
public sealed record LayoutDraftResponse(LayoutDraft Draft, IReadOnlyList<LayoutIssueEntry> Issues);

/// <summary>O versiune publicată pusă înapoi în ciornă: ciorna nouă.</summary>
public sealed record LayoutRestoreResponse(LayoutDraft Draft);

/// <summary>Ce ar face publicarea, fără să schimbe ceva: ce o oprește, cum se schimbă locațiile și dacă se poate.</summary>
public sealed record LayoutPreviewResponse(IReadOnlyList<LayoutIssueEntry> Issues, LayoutChangeEntry Change, bool CanPublish);

/// <summary>Versiunea tocmai publicată.</summary>
public sealed record LayoutPublishResponse(LayoutVersionInfo Version);

/// <summary>Versiunile publicate, cea mai nouă întâi.</summary>
public sealed record LayoutVersionsResponse(IReadOnlyList<LayoutVersionInfo> Versions);

/// <summary>O versiune publicată, cu documentul ei.</summary>
public sealed record LayoutVersionResponse(LayoutVersionDetail Version);

/// <summary>O versiune publicată: numărul, când, cine, câte locații de raft a avut și documentul.</summary>
public sealed record LayoutVersionDetail(int Number, DateTimeOffset PublishedAt, string PublishedBy, int Locations, WarehouseLayout Layout)
{
    public static LayoutVersionDetail From(LayoutVersion version) =>
        new(version.Number, version.PublishedAt, version.PublishedBy, version.Locations, version.Layout);
}

/// <summary>O regulă încălcată: câmpul din document, ca în JSON (<c>racks[3].row</c>), și mesajul.</summary>
public sealed record LayoutIssueEntry(string Field, string Message)
{
    public static IReadOnlyList<LayoutIssueEntry> From(IReadOnlyList<LayoutIssue> issues) => [.. issues.Select(issue => new LayoutIssueEntry(FieldOf(issue.Field), issue.Message))];

    /// <summary>Câmpul ca în JSON: <c>Racks[3].StorageClass</c> → <c>racks[3].storageClass</c>.</summary>
    public static string FieldOf(string field) => string.Join('.', field.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}

/// <summary>Cum se schimbă locațiile: codurile celor noi și ale celor scoase, câte rămân și marfa de pe cele scoase.</summary>
public sealed record LayoutChangeEntry(IReadOnlyList<string> Added, IReadOnlyList<string> Removed, int Kept, IReadOnlyList<LocationInUseEntry> InUse)
{
    public static LayoutChangeEntry From(LayoutChange change) => new(
        [.. change.Added.Select(location => location.Code)],
        [.. change.Removed.Select(location => location.Code)],
        change.Kept,
        LocationInUseEntry.From(change.InUse));
}

/// <summary>O locație de scos care are încă marfă: codul și ce e pe ea.</summary>
public sealed record LocationInUseEntry(string Code, IReadOnlyList<StockInUseEntry> Stock)
{
    public static IReadOnlyList<LocationInUseEntry> From(IReadOnlyList<LocationInUse> locations) =>
        [.. locations.Select(location => new LocationInUseEntry(location.Code, [.. location.Stock.Select(StockInUseEntry.From)]))];
}

/// <summary>Un produs de pe o locație de scos: codul, numele, cât și unitatea.</summary>
public sealed record StockInUseEntry(string Product, string Name, decimal Quantity, string Unit)
{
    public static StockInUseEntry From(Domain.Warehouse.StockItem item) => new(item.ProductCode, item.ProductName, Quantities.Normalized(item.Quantity), item.Unit);
}
