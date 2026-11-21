using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Modules.Planning.Http;

/// <summary>
/// Paginile Planificare (coloanele și harta planului zilei, <c>Assets/pages/planning.js</c>) și Curse
/// (drumul fiecărei mașini, <c>Assets/pages/trips.js</c>). Conținutul îl desenează JavaScript-ul,
/// din <c>/api/plan</c>; panoul principal e al modulului (<see cref="PlanningModule.Home"/>).
/// </summary>
public sealed class PlanningPagesController : Controller
{
    [HttpGet("planning")]
    public IActionResult Index()
    {
        ViewData["Title"] = "Planificare";

        return View("~/Modules/Planning/Views/Index.cshtml");
    }

    [HttpGet("trips")]
    public IActionResult Trips()
    {
        ViewData["Title"] = "Curse";

        return View("~/Modules/Planning/Views/Trips.cshtml");
    }
}
