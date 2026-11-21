using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Modules.Fleet.Http;

/// <summary>
/// Pagina Vehicule: mașinile flotei proprii, cea aleasă încărcată în 3D și opririle ei
/// (<c>Assets/pages/vehicles.js</c>, din <c>/api/plan</c>).
/// </summary>
public sealed class FleetPagesController : Controller
{
    [HttpGet("vehicles")]
    public IActionResult Index()
    {
        ViewData["Title"] = "Vehicule";

        return View("~/Modules/Fleet/Views/Index.cshtml");
    }
}
