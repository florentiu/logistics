using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.LoadPlans;
using Logistics.Web.Warehouse;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.LoadPlans;

/// <summary>
/// Simulările de încărcare (<see cref="LoadPlanService"/>):
/// <code>
/// POST   /api/load-plans       { name, space }   una nouă, goală, în spațiul standard cu cheia dată
/// PUT    /api/load-plans/{id}  { plan }          o salvează, peste versiunea din ea (409: salvată între timp)
/// DELETE /api/load-plans/{id}                    o șterge
/// GET    /api/load-plans/products?q=             produsele cu paletul complet în fișă, după cod sau denumire
/// </code>
/// Documentul (<c>plan</c>) are forma din <see cref="LoadPlanJson"/>. Una care nu respectă regulile:
/// 422, cu toate problemele în <c>problems</c>; una ștearsă: 404.
/// </summary>
[ApiController]
[Route("api/load-plans")]
public sealed class LoadPlansApiController(LoadPlanService plans) : Controller
{
    [HttpPost]
    public Task<IActionResult> CreateAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateLoadPlanRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => plans.CreateAsync(request?.Name ?? "", request?.Space ?? "", cancellationToken));

    [HttpPut("{id:int}")]
    public Task<IActionResult> SaveAsync(int id, [FromBody] SaveLoadPlanRequest request, CancellationToken cancellationToken) =>
        request.Plan is { } plan
            ? AttemptAsync(() => plans.SaveAsync(plan with { Id = id }, cancellationToken))
            : Task.FromResult<IActionResult>(Problem(detail: "Trimite simularea.", statusCode: StatusCodes.Status422UnprocessableEntity));

    [HttpGet("products")]
    public async Task<IActionResult> ProductsAsync([FromQuery] string? q, CancellationToken cancellationToken) =>
        Json(new JsonObject
        {
            ["products"] = new JsonArray([.. (await plans.ProductsAsync(q ?? "", cancellationToken)).Select(sheet => JsonSerializer.SerializeToNode(ProductSheetResponse.From(sheet), JsonSerializerOptions.Web))]),
        });

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            await plans.DeleteAsync(id, cancellationToken);
        }
        catch (LoadPlanNotFoundException missing)
        {
            return Problem(detail: missing.Message, statusCode: StatusCodes.Status404NotFound);
        }

        return NoContent();
    }

    private async Task<IActionResult> AttemptAsync(Func<Task<LoadPlan>> step)
    {
        try
        {
            return Json(new JsonObject { ["plan"] = LoadPlanJson.Plan(await step()) });
        }
        catch (InvalidLoadPlanException invalid)
        {
            var problem = new ProblemDetails { Detail = invalid.Message, Status = StatusCodes.Status422UnprocessableEntity };
            problem.Extensions["problems"] = invalid.Problems;

            return UnprocessableEntity(problem);
        }
        catch (LoadPlanNotFoundException missing)
        {
            return Problem(detail: missing.Message, statusCode: StatusCodes.Status404NotFound);
        }
    }
}

/// <summary>Numele simulării noi și cheia spațiului standard (<see cref="CargoSpaces"/>).</summary>
public sealed record CreateLoadPlanRequest(string? Name, string? Space);

/// <summary>Simularea de salvat, cu versiunea pe care a văzut-o pagina.</summary>
public sealed record SaveLoadPlanRequest(LoadPlan? Plan);
