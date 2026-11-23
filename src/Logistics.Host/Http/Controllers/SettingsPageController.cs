using Logistics.Platform.Modules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Host.Http.Controllers;

/// <summary>
/// Pagina Setări (<c>Assets/pages/settings.js</c>, cu <c>/api/settings</c>). O vede oricine e în cont;
/// doar administratorul o poate schimba, ceilalți au formularul oprit.
/// </summary>
public sealed class SettingsPageController(IAuthorizationService authorization) : Controller
{
    [HttpGet("settings")]
    public async Task<IActionResult> IndexAsync()
    {
        ViewData["Title"] = "Setări";
        var canEdit = (await authorization.AuthorizeAsync(User, PlatformPermissions.ChangeSettings).ConfigureAwait(false)).Succeeded;

        return View("~/Views/Settings/Index.cshtml", canEdit);
    }
}
