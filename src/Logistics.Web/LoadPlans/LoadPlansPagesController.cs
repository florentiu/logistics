using Logistics.Domain.LoadPlans;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.LoadPlans;

/// <summary>
/// Paginile Simulări încărcare: lista (cu una nouă) și editorul unei simulări, cu containerul sau
/// remorca în 3D (<c>Assets/pages/load-plans.js</c> face pașii prin <see cref="LoadPlansApiController"/>).
/// </summary>
public sealed class LoadPlansPagesController(LoadPlanService plans) : Controller
{
    /// <summary>Simulările, cele salvate mai recent întâi.</summary>
    [HttpGet("load-plans")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Simulări încărcare";

        return View("~/Views/LoadPlans/Index.cshtml", await plans.AllAsync(cancellationToken));
    }

    /// <summary>O simulare: marfa, spațiul și așezarea în 3D.</summary>
    [HttpGet("load-plans/{id:int}")]
    public async Task<IActionResult> PlanAsync(int id, CancellationToken cancellationToken)
    {
        LoadPlan plan;
        try
        {
            plan = await plans.GetAsync(id, cancellationToken);
        }
        catch (LoadPlanNotFoundException)
        {
            return NotFound();
        }

        ViewData["Title"] = plan.Name;

        return View("~/Views/LoadPlans/Plan.cshtml", plan);
    }
}
