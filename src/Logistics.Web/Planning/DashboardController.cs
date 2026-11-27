using Logistics.Domain.Planning.Dashboard;
using Logistics.Web.Accounts;
using Logistics.Web.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Planning;

/// <summary>
/// <code>
/// GET /api/dashboard   aranjarea salvată, valorile implicite și widgeturile
/// PUT /api/dashboard   {widgets: [{id: "attention", x: 0, y: 0, w: 6, h: 6}, …]}
/// </code>
/// Aranjarea panoului principal, pentru toată firma (<see cref="DashboardLayouts"/>): doar
/// administratorul o schimbă.
/// </summary>
[ApiController]
public sealed class DashboardController(DashboardLayouts layouts, DashboardLayoutValidator validator, IAuthorizationService authorization) : Controller
{
    [HttpGet("api/dashboard")]
    public async Task<DashboardResponse> IndexAsync(CancellationToken cancellationToken)
    {
        var layout = await layouts.LoadAsync(cancellationToken).ConfigureAwait(false);
        var canArrange = (await authorization.AuthorizeAsync(User, Permissions.ChangeSettings).ConfigureAwait(false)).Succeeded;

        return new DashboardResponse(layout, DashboardLayout.Default, DashboardLayout.Kinds, canArrange);
    }

    [HttpPut("api/dashboard")]
    [Authorize(Permissions.ChangeSettings)]
    [ProducesResponseType<DashboardLayout>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveAsync([FromBody] DashboardLayout layout, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(layout, cancellationToken);
        if (!result.IsValid)
        {
            return this.FieldErrors($"Aranjarea nu s-a salvat: {result.Errors[0].ErrorMessage}", ApiProblems.Errors(result));
        }
        await layouts.SaveAsync(layout, cancellationToken);

        return Json(layout);
    }
}

public sealed record DashboardResponse(DashboardLayout Layout, DashboardLayout Default, IReadOnlyList<DashboardWidgetKind> Kinds, bool CanArrange);
