using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Shell;

/// <summary>
/// Pagina principală (/): panoul Planificării (indicatorii zilei și widgeturile, aranjate de administrator).
/// </summary>
public sealed class HomeController : Controller
{
    public const string Title = "Panou principal";

    [HttpGet("")]
    public IActionResult Index()
    {
        ViewData["Title"] = Title;

        return View("~/Views/Planning/Dashboard.cshtml");
    }
}
