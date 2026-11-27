using System.Globalization;
using Logistics.Web.Http;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Planning;

/// <summary>
/// Paginile Planificare (coloanele și harta planului zilei, <c>Assets/pages/planning.js</c>) și Curse
/// (drumul fiecărei mașini, <c>Assets/pages/trips.js</c>). Conținutul îl desenează JavaScript-ul,
/// din <c>/api/plan</c>. Cu <c>?date=</c> altă zi decât azi, amândouă arată planul confirmat al
/// zilei, doar de citit. Panoul principal (<c>Views/Planning/Dashboard.cshtml</c>) îl deschide
/// <see cref="Shell.HomeController"/>.
/// </summary>
public sealed class PlanningPagesController(TimeProvider clock) : Controller
{
    [HttpGet("planning")]
    public IActionResult Index()
    {
        ViewData["Title"] = "Planificare";

        return View("~/Views/Planning/Index.cshtml", PlanDayPage.Of(Request, clock));
    }

    [HttpGet("trips")]
    public IActionResult Trips()
    {
        ViewData["Title"] = "Curse";

        return View("~/Views/Planning/Trips.cshtml", PlanDayPage.Of(Request, clock));
    }
}

/// <summary>Ziua arătată de Planificare și Curse: azi (planul în lucru) sau alta (planul ei confirmat, doar de citit).</summary>
/// <param name="Day">Ziua.</param>
/// <param name="IsToday">E azi: planul se poate schimba și confirma.</param>
public sealed record PlanDayPage(DateOnly Day, bool IsToday)
{
    public string Value => Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Ziua din <c>?date=</c>, implicit azi.</summary>
    public static PlanDayPage Of(HttpRequest request, TimeProvider clock)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var day = request.AskedDay ?? today;

        return new PlanDayPage(day, day == today);
    }
}
