using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Tms.Web.Modules.Orders.Infrastructure;

namespace Tms.Web.Modules.Orders.Http;

/// <summary>
/// <c>GET /api/orders?from=2026-11-13 00:00:00&amp;to=2026-11-14 23:59:59</c>: toate comenzile
/// primite în interval (fără paginare).
/// </summary>
public sealed class OrdersApiController(OrderSearch orders) : Controller
{
    private const string Format = "yyyy-MM-dd HH:mm:ss";

    [HttpGet("api/orders")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
    {
        if (Valid(from) is not { } start || Valid(to) is not { } end)
        {
            return new JsonResult(new { error = "Parametrii from și to trebuie să fie de forma YYYY-MM-DD HH:MM:SS." }) { StatusCode = StatusCodes.Status400BadRequest };
        }

        var filter = new OrderFilter("received_at >= @from AND received_at <= @to", new Dapper.DynamicParameters(new { from = start, to = end }));
        var rows = await orders.RowsAsync(filter, "received_at, id", cancellationToken: cancellationToken);

        return Json(new JsonArray([.. rows.Select(row => (JsonNode?)OrderSearch.Present(row))]));
    }

    // o oră care există (PHP muta „2026-02-30” în martie; aici e refuzată, ca data de pe foi)
    private static DateTime? Valid(string? value) =>
        DateTime.TryParseExact(value, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;
}
