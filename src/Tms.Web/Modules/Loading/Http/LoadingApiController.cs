using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Loading;
using Tms.Shared;
using Tms.Warehouse;

namespace Tms.Web.Modules.Loading.Http;

/// <summary><c>POST /api/loads/load { date: Y-m-d, load: cheia }</c>: s-a încărcat (comenzile ies din depozit).</summary>
[ApiController]
public sealed class LoadingApiController(LoadingService loading) : Controller
{
    [HttpPost("api/loads/load")]
    public async Task<IActionResult> LoadAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body, CancellationToken cancellationToken)
    {
        var key = body?["load"].ReadString() ?? "";
        // o zi care există (PHP muta „2026-02-30” în martie; aici e refuzată, ca data de pe foi)
        if (!DateOnly.TryParseExact(body?["date"].ReadString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) || key.Length == 0)
        {
            return Refused("Alege planul (ziua) și încărcătura.");
        }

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
