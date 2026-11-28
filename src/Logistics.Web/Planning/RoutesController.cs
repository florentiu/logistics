using System.Globalization;
using System.Text.RegularExpressions;
using Logistics.Domain.Geo;
using Logistics.Domain.Planning.Routing;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Planning;

/// <summary><c>GET /api/routes?p=lng,lat;lng,lat;...</c>: drumul real printre puncte (serverul de rutare), pentru hartă.</summary>
[ApiController]
public sealed partial class RoutesController(IRoadNetwork roads) : ControllerBase
{
    private const int MaxPoints = 100;

    [HttpGet("api/routes")]
    [ProducesResponseType<RoadRouteResponse>(StatusCodes.Status200OK)]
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
            ? Ok(new RoadRouteResponse([.. route.Coords.Select(point => new[] { point.Lat, point.Lng })], route.Km, route.Minutes))
            : Problem(detail: "Serverul de rutare nu răspunde.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    // lng,lat;lng,lat... (cel puțin două puncte)
    [GeneratedRegex(@"^-?\d{1,3}(?:\.\d+)?,-?\d{1,3}(?:\.\d+)?(?:;-?\d{1,3}(?:\.\d+)?,-?\d{1,3}(?:\.\d+)?)+$")]
    private static partial Regex Points();
}

/// <summary>Drumul real printre puncte: punctele lui ([lat, lng], cum le desenează harta), km și minutele de mers.</summary>
public sealed record RoadRouteResponse(IReadOnlyList<double[]> Coords, double Km, double Minutes);
