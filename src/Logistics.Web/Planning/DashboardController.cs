using Logistics.Domain.Planning.Dashboard;
using Logistics.Web.Accounts;
using Logistics.Web.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Planning;

/// <summary>
/// <code>
/// PUT /api/dashboard   {widgets: [{id: "attention", x: 0, y: 0, w: 6, h: 6}, …]}
/// </code>
/// Aranjarea panoului principal, pentru toată firma (<see cref="DashboardLayouts"/>): doar
/// administratorul o schimbă.
/// </summary>
[ApiController]
public sealed class DashboardController(DashboardLayouts layouts, DashboardLayoutValidator validator) : Controller
{
    [HttpPut("api/dashboard")]
    [Authorize(Permissions.ChangeSettings)]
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
