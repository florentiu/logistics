using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Planning;
using Tms.Shared;

namespace Tms.Web.Modules.Planning.Http;

/// <summary>
/// <code>
/// GET    /api/plan           planul de azi (propunere + mutări)
/// POST   /api/plan/moves     {orders: ["CMD-30001"], target: "platforma" | "vehicle:v1" | null}
/// DELETE /api/plan/moves     anulează toate mutările
/// POST   /api/plan/confirm   confirmă planul de azi
/// </code>
/// </summary>
public sealed class PlanController(PlanService planning) : Controller
{
    [HttpGet("api/plan")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken) =>
        Json((await planning.PlanAsync(cancellationToken)).ToJson());

    [HttpPost("api/plan/moves")]
    public async Task<IActionResult> MoveAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? input, CancellationToken cancellationToken)
    {
        var body = input as JsonObject;
        var orders = Strings(body?["orders"]);
        var target = body?["target"];

        if (orders.Count == 0 || !await planning.IsTargetAsync(target, cancellationToken))
        {
            return new JsonResult(new { error = "Comandă sau destinație necunoscută." }) { StatusCode = StatusCodes.Status422UnprocessableEntity };
        }
        // IsTargetAsync a verificat deja: un text gol înseamnă „înapoi la propunerea automată”
        var text = target?.GetValueKind() == JsonValueKind.String ? target.GetValue<string>() : "";
        await planning.MoveAsync(orders, text.Length > 0 ? MoveTarget.Parse(text) : null, cancellationToken);

        return Json((await planning.PlanAsync(cancellationToken)).ToJson());
    }

    [HttpDelete("api/plan/moves")]
    public async Task<IActionResult> ClearMovesAsync(CancellationToken cancellationToken)
    {
        await planning.ClearMovesAsync(cancellationToken);

        return Json((await planning.PlanAsync(cancellationToken)).ToJson());
    }

    [HttpPost("api/plan/confirm")]
    public async Task<IActionResult> ConfirmAsync(CancellationToken cancellationToken)
    {
        try
        {
            return Json((await planning.ConfirmAsync(cancellationToken)).ToJson());
        }
        catch (DomainException exception)
        {
            return new JsonResult(new { error = exception.Message }) { StatusCode = StatusCodes.Status422UnprocessableEntity };
        }
    }

    // ca (array) din PHP: un text singur devine o listă; din listă rămân doar textele
    private static List<string> Strings(JsonNode? value) => value switch
    {
        JsonArray list => [.. list.Where(n => n?.GetValueKind() == JsonValueKind.String).Select(n => n!.GetValue<string>())],
        JsonValue single when single.GetValueKind() == JsonValueKind.String => [single.GetValue<string>()],
        _ => [],
    };
}
