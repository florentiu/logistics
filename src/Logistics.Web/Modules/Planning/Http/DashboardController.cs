using Logistics.Web.Infrastructure;
using Logistics.Web.Modules.Planning.Dashboard;
using Logistics.Web.Modules.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Modules.Planning.Http;

/// <summary>
/// <code>
/// PUT /api/dashboard   {widgets: [{id: "attention", x: 0, y: 0, w: 6, h: 6}, …]}
/// </code>
/// Aranjarea panoului principal, pentru toată firma: doar administratorul o schimbă. Pagina o
/// desenează din ce e salvat (<see cref="DashboardLayouts"/>), deci nu are nevoie de un GET.
/// </summary>
[ApiController]
public sealed class DashboardController(DashboardLayouts layouts, DashboardLayoutValidator validator) : Controller
{
    [HttpPut("api/dashboard")]
    [Authorize(PlatformModule.ChangeSettings)]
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
