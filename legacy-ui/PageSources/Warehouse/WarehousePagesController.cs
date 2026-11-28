using System.Text.Json;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Web.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Pagina Razor din Depozit încă neportată: configurația, randată pe server. Locațiile (harta, etichetele și 3D-ul)
/// sunt în aplicația React (<see cref="LocationsApiController"/>), ca stocul, produsele, depozitarea, culegerea,
/// inventarul și mișcările.
/// </summary>
public sealed class WarehousePagesController : Controller
{
    /// <summary>
    /// Configurația depozitului: editorul (hala, rafturile, zonele, rampele, echipamentele, clasele de
    /// marfă), cu ciorna, publicarea și versiunile (<c>Assets/pages/layout.js</c>, cu
    /// <see cref="LayoutApiController"/>). O vede oricine; doar administratorul o schimbă.
    /// </summary>
    [HttpGet("warehouse/layout")]
    public async Task<IActionResult> LayoutAsync(
        [FromServices] LayoutService layouts,
        [FromServices] IAuthorizationService authorization,
        CancellationToken cancellationToken)
    {
        var canEdit = (await authorization.AuthorizeAsync(User, Permissions.ChangeSettings).ConfigureAwait(false)).Succeeded;
        var state = JsonSerializer.SerializeToNode(await LayoutStateResponse.ReadAsync(layouts, canEdit, cancellationToken).ConfigureAwait(false), JsonSerializerOptions.Web)!;

        ViewData["Title"] = "Configurație";

        // codificatorul implicit scrie „<” ca secvență Unicode: textul nu poate închide elementul script
        return View("~/Views/Warehouse/Layout.cshtml", new LayoutPage(canEdit, state.ToJsonString()));
    }
}
