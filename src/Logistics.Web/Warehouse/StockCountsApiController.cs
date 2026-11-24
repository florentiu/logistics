using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Counts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Inventarul (<see cref="StockCountService"/>):
/// <code>
/// POST /api/counts                          { rows: ["A", "B"] | all: true, blind }   pornește: rafturile se blochează (cele deja la inventar rămân la el)
/// POST /api/counts/{id}/locations/{code}    { products: [{ product, quantity, name?, unit? }] }   ce s-a găsit pe raft
/// GET  /api/counts/{id}/differences         ce s-ar schimba la închidere, cu ce nu e numărat
/// POST /api/counts/{id}/close               diferențele intră în stoc, rafturile se deblochează
/// POST /api/counts/{id}/cancel              rafturile se deblochează, stocul rămâne
/// </code>
/// </summary>
[ApiController]
public sealed class StockCountsApiController(StockCountService counts, IWarehouseRepository warehouse) : Controller
{
    [HttpPost("api/counts")]
    public async Task<IActionResult> StartAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StartCountRequest? request, CancellationToken cancellationToken)
    {
        var rows = (request?.Rows ?? []).Select(row => row.Trim().ToUpperInvariant()).ToHashSet(StringComparer.Ordinal);
        var all = request?.All == true;
        // rafturile deja la alt inventar rămân acolo; se numără restul
        var chosen = (await warehouse.LocationsAsync(cancellationToken))
            .Where(location => location.IsRack && (all || rows.Contains(location.Row)))
            .ToList();
        var codes = chosen.Where(location => !StockCount.Holds(location)).Select(location => location.Code).ToList();

        return await StepAsync(async () =>
        {
            if (chosen.Count > 0 && codes.Count == 0)
            {
                throw new InvalidStockMoveException("Rafturile alese sunt deja la inventar.");
            }
            var count = await counts.StartAsync(codes, request?.Blind == true, cancellationToken);

            return new JsonObject { ["count"] = new JsonObject { ["id"] = count.Id, ["number"] = count.Number, ["locations"] = count.Locations.Count } };
        });
    }

    [HttpPost("api/counts/{id:int}/locations/{code}")]
    public Task<IActionResult> CountAsync(int id, string code, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CountRequest? request, CancellationToken cancellationToken) =>
        StepAsync(async () =>
        {
            if ((request?.Products ?? []).Any(p => p.Quantity is null))
            {
                throw new InvalidStockMoveException("Scrie cantitatea ca număr (0 dacă nu e).");
            }
            var count = await counts.CountAsync(
                id,
                code,
                [.. (request?.Products ?? []).Select(p => new CountedProduct(p.Product ?? "", p.Quantity!.Value, p.Name, p.Unit))],
                cancellationToken);

            return new JsonObject
            {
                ["location"] = CountJson.Location(count, count.Location(code.Trim().ToUpperInvariant())!),
                ["counted"] = count.CountedLocations,
                ["total"] = count.Locations.Count,
            };
        });

    [HttpGet("api/counts/{id:int}/differences")]
    public async Task<IActionResult> DifferencesAsync(int id, CancellationToken cancellationToken)
    {
        if (await counts.FindAsync(id, cancellationToken) is not { } count)
        {
            return Problem(detail: "Nu există inventarul.", statusCode: StatusCodes.Status404NotFound);
        }

        return Json(new JsonObject
        {
            ["differences"] = CountJson.Differences(count),
            ["uncounted"] = new JsonArray([.. count.Locations.Where(l => !l.IsCounted).Select(l => (JsonNode)l.Code)]),
        });
    }

    [HttpPost("api/counts/{id:int}/close")]
    public Task<IActionResult> CloseAsync(int id, CancellationToken cancellationToken) =>
        StepAsync(async () => new JsonObject { ["count"] = CountJson.Summary(await counts.CloseAsync(id, cancellationToken)) });

    [HttpPost("api/counts/{id:int}/cancel")]
    public Task<IActionResult> CancelAsync(int id, CancellationToken cancellationToken) =>
        StepAsync(async () => new JsonObject { ["count"] = CountJson.Summary(await counts.CancelAsync(id, cancellationToken)) });

    private async Task<IActionResult> StepAsync(Func<Task<JsonObject>> step)
    {
        try
        {
            return Json(await step());
        }
        catch (InvalidStockMoveException refused)
        {
            return Problem(detail: refused.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
        }
    }
}

/// <summary>Ce rafturi se numără: rândurile date sau toate (<see cref="All"/>), și dacă numărătoarea e oarbă.</summary>
public sealed record StartCountRequest(IReadOnlyList<string>? Rows, bool? All, bool? Blind);

/// <summary>Ce s-a găsit pe un raft.</summary>
public sealed record CountRequest(IReadOnlyList<CountedRequest>? Products);

/// <summary>Un produs găsit: codul, cantitatea și, la unul neștiut, numele și unitatea.</summary>
public sealed record CountedRequest(string? Product, decimal? Quantity, string? Name, string? Unit);

/// <summary>
/// Inventarul ca JSON, pentru pagina numărătorii (<c>Assets/pages/counts.js</c>) și API. La o
/// numărătoare oarbă deschisă, cât era pe raft nu se trimite (nici în sursa paginii).
/// </summary>
public static class CountJson
{
    public static JsonObject Count(StockCount count) => new()
    {
        ["id"] = count.Id,
        ["number"] = count.Number,
        ["status"] = count.Status.Value,
        ["blind"] = count.Blind,
        ["startedAt"] = count.StartedAt.ToString("O", CultureInfo.InvariantCulture),
        ["startedBy"] = count.StartedBy,
        ["locations"] = new JsonArray([.. count.Locations.Select(location => (JsonNode)Location(count, location))]),
    };

    public static JsonObject Summary(StockCount count) => new()
    {
        ["id"] = count.Id,
        ["number"] = count.Number,
        ["status"] = count.Status.Value,
        ["differences"] = count.Differences.Count,
    };

    public static JsonObject Location(StockCount count, CountLocation location)
    {
        var hidden = count.Blind && count.Status == CountStatus.Open;

        return new JsonObject
        {
            ["code"] = location.Code,
            ["countedAt"] = location.CountedAt?.ToString("O", CultureInfo.InvariantCulture),
            ["countedBy"] = location.CountedBy,
            ["lines"] = new JsonArray([.. location.Lines.Select(line => (JsonNode)new JsonObject
            {
                ["product"] = line.ProductCode,
                ["name"] = line.ProductName,
                ["unit"] = line.Unit,
                ["expected"] = hidden ? null : Quantities.Normalized(line.Expected),
                ["counted"] = line.Counted is { } counted ? Quantities.Normalized(counted) : null,
            })]),
        };
    }

    public static JsonArray Differences(StockCount count) =>
    [
        .. count.Differences.Select(entry => (JsonNode)new JsonObject
        {
            ["location"] = entry.Location,
            ["product"] = entry.Line.ProductCode,
            ["name"] = entry.Line.ProductName,
            ["unit"] = entry.Line.Unit,
            ["expected"] = Quantities.Normalized(entry.Line.Expected),
            ["counted"] = Quantities.Normalized(entry.Line.Counted ?? 0),
            ["difference"] = Quantities.Normalized(entry.Line.Difference ?? 0),
        }),
    ];
}
