using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Kernel;
using Logistics.Orders.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Orders.Http;

/// <summary>
/// <c>GET /api/orders?from=2026-11-13T00:00:00&amp;to=2026-11-15T00:00:00</c>: toate comenzile
/// primite în intervalul [from, to), fără paginare. Orele sunt ISO 8601: fără fus, ora României;
/// cu fus (<c>2026-11-13T00:00:00+02:00</c>, <c>…Z</c>), momentul acela.
/// </summary>
[ApiController]
public sealed class OrdersApiController(OrderSearch orders) : Controller
{
    [HttpGet("api/orders")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
    {
        if (Moment(from) is not { } start || Moment(to) is not { } end)
        {
            return Problem(
                detail: "Parametrii from și to sunt ore ISO 8601: 2026-11-13T00:00:00 (ora României) sau cu fusul, 2026-11-13T00:00:00+02:00.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var filter = new OrderFilter("received_at >= @from AND received_at < @to", new Dapper.DynamicParameters(new { from = start, to = end }));
        var rows = await orders.FindAsync(filter, "received_at, id", cancellationToken: cancellationToken);

        return Json(new JsonArray([.. rows.Select(row => (JsonNode?)OrderSearch.Present(row))]));
    }

    /// <summary>Un moment ISO 8601: fără fus, în ora României; cu fus (sau Z), momentul acela.</summary>
    private static DateTimeOffset? Moment(string? value) =>
        DateTime.TryParseExact(value, ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            ? RomanianClock.At(local)
            : DateTimeOffset.TryParseExact(
                value,
                ["yyyy-MM-dd'T'HH:mm:sszzz", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", "yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var moment)
                ? moment
                : null;
}
