using Logistics.Domain.Loading;
using Logistics.Domain.Warehouse;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Loading;

/// <summary>
/// <c>POST /api/loads/load { date: yyyy-MM-dd, load: cheia }</c>: s-a încărcat (comenzile ies din depozit). Un
/// refuz e 422 (ProblemDetails, cu mesajul în <c>detail</c>). Lista e în <see cref="LoadListApiController"/>.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class LoadingApiController(LoadingService loading) : ControllerBase
{
    [HttpPost("api/loads/load")]
    [ProducesResponseType<LoadChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoadChangeResponse>> LoadAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] LoadRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Date is not { } date || string.IsNullOrEmpty(request.Load))
        {
            return Refused("Alege planul (ziua) și încărcătura.");
        }
        var key = request.Load;

        Load load;
        try
        {
            load = await loading.LoadAsync(date, key, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidLoadException or InvalidStockMoveException)
        {
            return Refused(exception.Message);
        }

        return new LoadChangeResponse(new LoadChange(load.Key, load.Title, load.Status.Value, load.Orders.Count, load.Parcels));
    }

    private ObjectResult Refused(string error) => Problem(detail: error, statusCode: StatusCodes.Status422UnprocessableEntity);
}

/// <summary>Ziua planului (yyyy-MM-dd) și cheia încărcăturii.</summary>
public sealed record LoadRequest(DateOnly? Date, string? Load);

/// <summary>Încărcătura, după încărcare.</summary>
public sealed record LoadChangeResponse(LoadChange Load);

/// <summary>O încărcătură după încărcare: cheia, numele, starea (cheia), câte comenzi și colete au ieșit din depozit.</summary>
public sealed record LoadChange(string Key, string Title, string Status, int Orders, int Parcels);
