using System.Text.Json.Nodes;
using Logistics.Domain.Inbound;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Web.Accounts;
using Logistics.Web.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Configurația depozitului (<see cref="LayoutService"/>): o citește oricine, o schimbă și o
/// publică administratorul (<see cref="Permissions.ChangeSettings"/>).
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
    public async Task<IActionResult> GetAsync([FromServices] InboundRules inbound, CancellationToken cancellationToken) =>
        Json(await LayoutJson.StateAsync(layouts, (await authorization.AuthorizeAsync(User, Permissions.ChangeSettings)).Succeeded, inbound.DockNumbers, cancellationToken));

    [HttpPut("api/warehouse/layout/draft")]
    [Authorize(Permissions.ChangeSettings)]
    public async Task<IActionResult> SaveDraftAsync([FromBody] DraftRequest request, CancellationToken cancellationToken)
    {
        if (request.Layout is null || request.Revision is not { } revision)
        {
            return Refused("Trimite configurația și revizia ciornei pe care ai văzut-o.");
        }
        try
        {
            var (draft, issues) = await layouts.SaveDraftAsync(request.Layout, revision, cancellationToken);

            return Json(new JsonObject { ["draft"] = LayoutJson.Draft(draft), ["issues"] = LayoutJson.Issues(issues) });
        }
        catch (InvalidLayoutException invalid)
        {
            return Invalid(invalid);
        }
    }

    [HttpPost("api/warehouse/layout/preview")]
    [Authorize(Permissions.ChangeSettings)]
    public async Task<IActionResult> PreviewAsync([FromBody] PreviewRequest request, CancellationToken cancellationToken)
    {
        if (request.Layout is null)
        {
            return Refused("Trimite configurația.");
        }
        var preview = await layouts.PreviewAsync(request.Layout, cancellationToken);

        return Json(new JsonObject
        {
            ["issues"] = LayoutJson.Issues(preview.Issues),
            ["change"] = LayoutJson.Change(preview.Change),
            ["canPublish"] = preview.CanPublish,
        });
    }

    [HttpPost("api/warehouse/layout/publish")]
    [Authorize(Permissions.ChangeSettings)]
    public async Task<IActionResult> PublishAsync([FromBody] RevisionRequest request, CancellationToken cancellationToken)
    {
        if (request.Revision is not { } revision)
        {
            return Refused("Trimite revizia ciornei pe care ai văzut-o.");
        }
        try
        {
            var version = await layouts.PublishAsync(revision, cancellationToken);

            return Json(new JsonObject { ["version"] = LayoutJson.Version(version.Info) });
        }
        catch (InvalidLayoutException invalid)
        {
            return Invalid(invalid);
        }
    }

    [HttpGet("api/warehouse/layout/versions")]
    public async Task<IActionResult> VersionsAsync(CancellationToken cancellationToken) =>
        Json(new JsonObject { ["versions"] = new JsonArray([.. (await layouts.VersionsAsync(cancellationToken)).Select(LayoutJson.Version)]) });

    [HttpGet("api/warehouse/layout/versions/{number:int}")]
    public async Task<IActionResult> VersionAsync(int number, CancellationToken cancellationToken)
    {
        if (await layouts.VersionAsync(number, cancellationToken) is not { } version)
        {
            return Problem(detail: $"Nu există versiunea {number}.", statusCode: StatusCodes.Status404NotFound);
        }
        var json = LayoutJson.Version(version.Info);
        json["layout"] = LayoutJson.Document(version.Layout);

        return Json(new JsonObject { ["version"] = json });
    }

    [HttpPost("api/warehouse/layout/versions/{number:int}/restore")]
    [Authorize(Permissions.ChangeSettings)]
    public async Task<IActionResult> RestoreAsync(int number, [FromBody] RevisionRequest request, CancellationToken cancellationToken)
    {
        if (request.Revision is not { } revision)
        {
            return Refused("Trimite revizia ciornei pe care ai văzut-o.");
        }
        try
        {
            return Json(new JsonObject { ["draft"] = LayoutJson.Draft(await layouts.RestoreAsync(number, revision, cancellationToken)) });
        }
        catch (InvalidLayoutException invalid)
        {
            return Invalid(invalid);
        }
    }

    /// <summary>422: regulile încălcate pe câmpuri și, dacă e cazul, locațiile scoase care au marfă.</summary>
    private ObjectResult Invalid(InvalidLayoutException invalid)
    {
        var result = invalid.Issues.Count > 0
            ? this.FieldErrors(invalid.Message, invalid.Issues.Select(issue => KeyValuePair.Create(LayoutJson.Field(issue.Field), issue.Message)))
            : Refused(invalid.Message);
        if (invalid.InUse.Count > 0 && result.Value is ProblemDetails problem)
        {
            problem.Extensions["inUse"] = LayoutJson.InUse(invalid.InUse);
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
