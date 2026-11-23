using System.Text.Json.Nodes;
using Logistics.Loading.Domain;
using Logistics.Platform.Modules;
using Logistics.Warehouse.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Loading.Http;

/// <summary><c>POST /api/loads/load { date: yyyy-MM-dd, load: cheia }</c>: s-a încărcat (comenzile ies din depozit).</summary>
[ApiController]
public sealed class LoadingApiController(LoadingService loading) : Controller
{
    [HttpPost("api/loads/load")]
    public async Task<IActionResult> LoadAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] LoadRequest? request, CancellationToken cancellationToken)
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

        return Json(new JsonObject
        {
            ["load"] = new JsonObject
            {
                ["key"] = load.Key,
                ["title"] = load.Title,
                ["status"] = load.Status.Value,
                ["orders"] = load.Orders.Count,
                ["parcels"] = load.Parcels,
            },
        });
    }

    private ObjectResult Refused(string error) => Problem(detail: error, statusCode: StatusCodes.Status422UnprocessableEntity);
}

/// <summary>Ziua planului (yyyy-MM-dd) și cheia încărcăturii.</summary>
public sealed record LoadRequest(DateOnly? Date, string? Load);
