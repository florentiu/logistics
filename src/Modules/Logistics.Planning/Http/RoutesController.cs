using System.Globalization;
using System.Text.RegularExpressions;
using Logistics.Kernel.Geo;
using Logistics.Planning.Domain.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Planning.Http;

/// <summary><c>GET /api/routes?p=lng,lat;lng,lat;...</c>: drumul real printre puncte (serverul de rutare), pentru hartă.</summary>
[ApiController]
public sealed partial class RoutesController(IRoadNetwork roads) : Controller
{
    private const int MaxPoints = 100;

    [HttpGet("api/routes")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? p, CancellationToken cancellationToken)
    {
        var raw = p ?? "";
        if (!Points().IsMatch(raw) || raw.Count(c => c == ';') >= MaxPoints)
        {
            return Problem(detail: "Parametrul p: lng,lat;lng,lat;… (2–100 puncte).", statusCode: StatusCodes.Status400BadRequest);
        }

        var points = raw.Split(';').Select(pair =>
        {
            var parts = pair.Split(',');

            return new Point(double.Parse(parts[1], CultureInfo.InvariantCulture), double.Parse(parts[0], CultureInfo.InvariantCulture));
        }).ToList();

        return await roads.RouteAsync(points, cancellationToken) is { } route
            ? Json(route.ToJson())
            : Problem(detail: "Serverul de rutare nu răspunde.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    // lng,lat;lng,lat... (cel puțin două puncte)
    [GeneratedRegex(@"^-?\d{1,3}(?:\.\d+)?,-?\d{1,3}(?:\.\d+)?(?:;-?\d{1,3}(?:\.\d+)?,-?\d{1,3}(?:\.\d+)?)+$")]
    private static partial Regex Points();
}
