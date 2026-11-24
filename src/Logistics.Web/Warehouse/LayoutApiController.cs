using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Web.Accounts;
using Logistics.Web.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Configurația depozitului (<see cref="LayoutService"/>): o citește oricine, o schimbă și o
/// publică administratorul sau șeful de depozit (<see cref="Permissions.ConfigureWarehouse"/>).
/// <code>
/// GET  /api/warehouse/layout                               ciorna, ultima versiune publicată, ce oprește publicarea
/// PUT  /api/warehouse/layout/draft          { layout, revision }   salvează ciorna (409: salvată între timp)
/// POST /api/warehouse/layout/preview        { layout }             ce ar face publicarea, fără să schimbe ceva
/// POST /api/warehouse/layout/publish        { revision }           publică ciorna: face și scoate locațiile
/// GET  /api/warehouse/layout/versions                              versiunile publicate
/// GET  /api/warehouse/layout/versions/{n}                          o versiune, cu documentul ei
/// POST /api/warehouse/layout/versions/{n}/restore { revision }     versiunea, înapoi în ciornă
/// </code>
/// Documentul (<c>layout</c>) are forma din <c>Assets/three/warehouse/layout.js</c>; câmpurile din
/// erori sunt ale lui (<c>racks[3].row</c>).
/// </summary>
[ApiController]
public sealed class LayoutApiController(LayoutService layouts, IAuthorizationService authorization) : Controller
{
    [HttpGet("api/warehouse/layout")]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
    {
        var draft = await layouts.DraftAsync(cancellationToken);
        var published = await layouts.PublishedAsync(cancellationToken);
        var preview = await layouts.PreviewAsync(draft.Layout, cancellationToken);

        return Json(new JsonObject
        {
            ["draft"] = Draft(draft),
            ["published"] = published is null ? null : Version(published.Info),
            // ciorna diferă de ce e publicat (sau nu s-a publicat nimic)
            ["changed"] = published is null || published.Layout.ToJson() != draft.Layout.ToJson(),
            ["issues"] = Issues(preview.Issues),
            ["change"] = Change(preview.Change),
            ["canEdit"] = (await authorization.AuthorizeAsync(User, Permissions.ConfigureWarehouse)).Succeeded,
        });
    }

    [HttpPut("api/warehouse/layout/draft")]
    [Authorize(Permissions.ConfigureWarehouse)]
    public async Task<IActionResult> SaveDraftAsync([FromBody] DraftRequest request, CancellationToken cancellationToken)
    {
        if (request.Layout is null || request.Revision is not { } revision)
        {
            return Refused("Trimite configurația și revizia ciornei pe care ai văzut-o.");
        }
        try
        {
            var (draft, issues) = await layouts.SaveDraftAsync(request.Layout, revision, cancellationToken);

            return Json(new JsonObject { ["draft"] = Draft(draft), ["issues"] = Issues(issues) });
        }
        catch (InvalidLayoutException invalid)
        {
            return Invalid(invalid);
        }
    }

    [HttpPost("api/warehouse/layout/preview")]
    [Authorize(Permissions.ConfigureWarehouse)]
    public async Task<IActionResult> PreviewAsync([FromBody] PreviewRequest request, CancellationToken cancellationToken)
    {
        if (request.Layout is null)
        {
            return Refused("Trimite configurația.");
        }
        var preview = await layouts.PreviewAsync(request.Layout, cancellationToken);

        return Json(new JsonObject
        {
            ["issues"] = Issues(preview.Issues),
            ["change"] = Change(preview.Change),
            ["canPublish"] = preview.CanPublish,
        });
    }

    [HttpPost("api/warehouse/layout/publish")]
    [Authorize(Permissions.ConfigureWarehouse)]
    public async Task<IActionResult> PublishAsync([FromBody] RevisionRequest request, CancellationToken cancellationToken)
    {
        if (request.Revision is not { } revision)
        {
            return Refused("Trimite revizia ciornei pe care ai văzut-o.");
        }
        try
        {
            var version = await layouts.PublishAsync(revision, cancellationToken);

            return Json(new JsonObject { ["version"] = Version(version.Info) });
        }
        catch (InvalidLayoutException invalid)
        {
            return Invalid(invalid);
        }
    }

    [HttpGet("api/warehouse/layout/versions")]
    public async Task<IActionResult> VersionsAsync(CancellationToken cancellationToken) =>
        Json(new JsonObject { ["versions"] = new JsonArray([.. (await layouts.VersionsAsync(cancellationToken)).Select(Version)]) });

    [HttpGet("api/warehouse/layout/versions/{number:int}")]
    public async Task<IActionResult> VersionAsync(int number, CancellationToken cancellationToken)
    {
        if (await layouts.VersionAsync(number, cancellationToken) is not { } version)
        {
            return Problem(detail: $"Nu există versiunea {number}.", statusCode: StatusCodes.Status404NotFound);
        }
        var json = Version(version.Info);
        json["layout"] = Document(version.Layout);

        return Json(new JsonObject { ["version"] = json });
    }

    [HttpPost("api/warehouse/layout/versions/{number:int}/restore")]
    [Authorize(Permissions.ConfigureWarehouse)]
    public async Task<IActionResult> RestoreAsync(int number, [FromBody] RevisionRequest request, CancellationToken cancellationToken)
    {
        if (request.Revision is not { } revision)
        {
            return Refused("Trimite revizia ciornei pe care ai văzut-o.");
        }
        try
        {
            return Json(new JsonObject { ["draft"] = Draft(await layouts.RestoreAsync(number, revision, cancellationToken)) });
        }
        catch (InvalidLayoutException invalid)
        {
            return Invalid(invalid);
        }
    }

    /// <summary>Documentul cum se salvează (fără câmpurile goale), ca în <c>layout.js</c>.</summary>
    private static JsonNode? Document(WarehouseLayout layout) => JsonSerializer.SerializeToNode(layout, DocumentJson.Options);

    private static JsonObject Draft(LayoutDraft draft) => new()
    {
        ["layout"] = Document(draft.Layout),
        ["revision"] = draft.Revision,
        ["savedAt"] = draft.SavedAt?.ToString("O", RomanianFormat.Culture),
        ["savedBy"] = draft.SavedBy,
    };

    private static JsonObject Version(LayoutVersionInfo version) => new()
    {
        ["number"] = version.Number,
        ["publishedAt"] = version.PublishedAt.ToString("O", RomanianFormat.Culture),
        ["publishedBy"] = version.PublishedBy,
        ["locations"] = version.Locations,
    };

    private static JsonArray Issues(IReadOnlyList<LayoutIssue> issues) =>
        [.. issues.Select(issue => (JsonNode)new JsonObject { ["field"] = Field(issue.Field), ["message"] = issue.Message })];

    /// <summary>Cum se schimbă locațiile: câte, codurile (cele noi și cele scoase) și marfa de pe cele scoase.</summary>
    private static JsonObject Change(LayoutChange change) => new()
    {
        ["added"] = new JsonArray([.. change.Added.Select(location => (JsonNode)location.Code)]),
        ["removed"] = new JsonArray([.. change.Removed.Select(location => (JsonNode)location.Code)]),
        ["kept"] = change.Kept,
        ["inUse"] = InUse(change.InUse),
    };

    private static JsonArray InUse(IReadOnlyList<LocationInUse> locations) =>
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
    private static string Field(string field) => string.Join('.', field.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));

    /// <summary>422: regulile încălcate pe câmpuri și, dacă e cazul, locațiile scoase care au marfă.</summary>
    private ObjectResult Invalid(InvalidLayoutException invalid)
    {
        var result = invalid.Issues.Count > 0
            ? this.FieldErrors(invalid.Message, invalid.Issues.Select(issue => KeyValuePair.Create(Field(issue.Field), issue.Message)))
            : Refused(invalid.Message);
        if (invalid.InUse.Count > 0 && result.Value is ProblemDetails problem)
        {
            problem.Extensions["inUse"] = InUse(invalid.InUse);
        }

        return result;
    }

    private ObjectResult Refused(string error) => Problem(detail: error, statusCode: StatusCodes.Status422UnprocessableEntity);
}

/// <summary>Ciorna de salvat și revizia pe care a văzut-o pagina (0: încă nu e ciornă).</summary>
public sealed record DraftRequest(WarehouseLayout? Layout, int? Revision);

public sealed record PreviewRequest(WarehouseLayout? Layout);

/// <summary>Revizia ciornei pe care a văzut-o pagina.</summary>
public sealed record RevisionRequest(int? Revision);
