using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Layout;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Configurația depozitului ca JSON, la fel pentru API (<see cref="LayoutApiController"/>) și pentru
/// pagina editorului (<c>Views/Warehouse/Layout.cshtml</c>): documentul (forma din
/// <c>Assets/three/warehouse/layout.js</c>), ciorna, versiunile, problemele și schimbarea locațiilor.
/// </summary>
public static class LayoutJson
{
    /// <summary>
    /// Ce vede editorul: ciorna (sau, fără ea, versiunea publicată ori configurația de pornire), ultima
    /// versiune publicată, dacă ciorna diferă de ea, ce oprește publicarea, cum s-ar schimba locațiile,
    /// dacă omul o poate schimba și rampele de la Sosiri.
    /// </summary>
    public static async Task<JsonObject> StateAsync(LayoutService layouts, bool canEdit, IReadOnlyList<int> docks, CancellationToken cancellationToken)
    {
        var draft = await layouts.DraftAsync(cancellationToken).ConfigureAwait(false);
        var published = await layouts.PublishedAsync(cancellationToken).ConfigureAwait(false);
        var preview = await layouts.PreviewAsync(draft.Layout, cancellationToken).ConfigureAwait(false);

        return new JsonObject
        {
            ["draft"] = Draft(draft),
            ["published"] = published is null ? null : Version(published.Info),
            // ciorna diferă de ce e publicat (sau nu s-a publicat nimic)
            ["changed"] = published is null || published.Layout.ToJson() != draft.Layout.ToJson(),
            ["issues"] = Issues(preview.Issues),
            ["change"] = Change(preview.Change),
            ["canEdit"] = canEdit,
            ["docks"] = new JsonArray([.. docks.Select(number => (JsonNode)number)]),
        };
    }

    /// <summary>Documentul cum se salvează (fără câmpurile goale), ca în <c>layout.js</c>.</summary>
    public static JsonNode? Document(WarehouseLayout layout) => JsonSerializer.SerializeToNode(layout, DocumentJson.Options);

    public static JsonObject Draft(LayoutDraft draft) => new()
    {
        ["layout"] = Document(draft.Layout),
        ["revision"] = draft.Revision,
        ["savedAt"] = draft.SavedAt?.ToString("O", RomanianFormat.Culture),
        ["savedBy"] = draft.SavedBy,
    };

    public static JsonObject Version(LayoutVersionInfo version) => new()
    {
        ["number"] = version.Number,
        ["publishedAt"] = version.PublishedAt.ToString("O", RomanianFormat.Culture),
        ["publishedBy"] = version.PublishedBy,
        ["locations"] = version.Locations,
    };

    public static JsonArray Issues(IReadOnlyList<LayoutIssue> issues) =>
        [.. issues.Select(issue => (JsonNode)new JsonObject { ["field"] = Field(issue.Field), ["message"] = issue.Message })];

    /// <summary>Cum se schimbă locațiile: câte, codurile (cele noi și cele scoase) și marfa de pe cele scoase.</summary>
    public static JsonObject Change(LayoutChange change) => new()
    {
        ["added"] = new JsonArray([.. change.Added.Select(location => (JsonNode)location.Code)]),
        ["removed"] = new JsonArray([.. change.Removed.Select(location => (JsonNode)location.Code)]),
        ["kept"] = change.Kept,
        ["inUse"] = InUse(change.InUse),
    };

    public static JsonArray InUse(IReadOnlyList<LocationInUse> locations) =>
    [
        .. locations.Select(location => (JsonNode)new JsonObject
        {
            ["code"] = location.Code,
            ["stock"] = new JsonArray([.. location.Stock.Select(item => (JsonNode)new JsonObject
            {
                ["product"] = item.ProductCode,
                ["name"] = item.ProductName,
                ["quantity"] = Quantities.Normalized(item.Quantity),
                ["unit"] = item.Unit,
            })]),
        }),
    ];

    /// <summary>Câmpul ca în JSON: <c>Racks[3].StorageClass</c> → <c>racks[3].storageClass</c>.</summary>
    public static string Field(string field) => string.Join('.', field.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
