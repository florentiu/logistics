using Logistics.Domain.LoadPlans;
using Logistics.Web.Shell;
using Logistics.Web.Warehouse;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.LoadPlans;

/// <summary>
/// Simulările de încărcare (<see cref="LoadPlanService"/>):
/// <code>
/// GET    /api/load-plans?page=               cele salvate mai recent întâi, pe pagini
/// GET    /api/load-plans/{id}                una, cu versiunea peste care se salvează
/// GET    /api/load-plans/spaces              spațiile standard, cu valorile lor de pornire
/// POST   /api/load-plans       { name, space }   una nouă, goală, în spațiul standard cu cheia dată
/// PUT    /api/load-plans/{id}  { plan }          o salvează, peste versiunea din ea (409: salvată între timp)
/// DELETE /api/load-plans/{id}                    o șterge
/// GET    /api/load-plans/products?q=         produsele cu paletul complet în fișă, după cod sau denumire
/// </code>
/// O simulare care nu respectă regulile: 422, cu toate problemele în <c>problems</c>; una ștearsă: 404.
/// </summary>
[ApiController]
[Route("api/load-plans")]
public sealed class LoadPlansApiController(LoadPlanService plans) : ControllerBase
{
    [HttpGet]
    public async Task<LoadPlansResponse> ListAsync([FromQuery] int page = 1, CancellationToken cancellationToken = default)
    {
        var all = await plans.AllAsync(cancellationToken);
        var per = Pager.DefaultPerPage;
        var current = Math.Clamp(page, 1, Math.Max((all.Count + per - 1) / per, 1));

        return new LoadPlansResponse([.. all.Skip((current - 1) * per).Take(per).Select(LoadPlanEntry.From)], current, per, all.Count);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<LoadPlanResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> ShowAsync(int id, CancellationToken cancellationToken) => AttemptAsync(() => plans.GetAsync(id, cancellationToken));

    [HttpGet("spaces")]
    public CargoSpacesResponse Spaces() => new(CargoSpaces.All);

    [HttpPost]
    [ProducesResponseType<LoadPlanResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> CreateAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateLoadPlanRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => plans.CreateAsync(request?.Name ?? "", request?.Space ?? "", cancellationToken));

    [HttpPut("{id:int}")]
    [ProducesResponseType<LoadPlanResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> SaveAsync(int id, [FromBody] SaveLoadPlanRequest request, CancellationToken cancellationToken) =>
        request.Plan is { } plan
            ? AttemptAsync(() => plans.SaveAsync(plan with { Id = id }, cancellationToken))
            : Task.FromResult<IActionResult>(Problem(detail: "Trimite simularea.", statusCode: StatusCodes.Status422UnprocessableEntity));

    [HttpGet("products")]
    public async Task<LoadPlanProductsResponse> ProductsAsync([FromQuery] string? q, CancellationToken cancellationToken) =>
        new([.. (await plans.ProductsAsync(q ?? "", cancellationToken)).Select(ProductSheetResponse.From)]);

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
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
            return Ok(new LoadPlanResponse(await step()));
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
