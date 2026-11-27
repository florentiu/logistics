using Logistics.Domain.LoadPlans;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.LoadPlans;

/// <summary>
/// Paginile Simulări încărcare: lista (cu una nouă) și editorul unei simulări, cu containerul sau
/// remorca în 3D (<c>Assets/pages/load-plans.js</c> face pașii prin <see cref="LoadPlansApiController"/>).
/// </summary>
public sealed class LoadPlansPagesController(LoadPlanService plans) : Controller
{
    /// <summary>Simulările, cele salvate mai recent întâi, pe pagini (<c>?page=</c>).</summary>
    [HttpGet("load-plans")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken)
    {
        var all = await plans.AllAsync(cancellationToken);
        var pager = Pager.For(Request, all.Count);

        ViewData["Title"] = "Simulări încărcare";

        return View("~/Views/LoadPlans/Index.cshtml", new LoadPlansPage(pager.OnPage(all), pager));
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

/// <summary>Lista simulărilor, pe pagini.</summary>
/// <param name="Plans">Simulările paginii.</param>
/// <param name="Pager">Paginarea tuturor simulărilor.</param>
public sealed record LoadPlansPage(IReadOnlyList<LoadPlan> Plans, Pager Pager);
