using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Counts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Inventarul (<see cref="StockCountService"/>):
/// <code>
/// GET  /api/counts                          cele în lucru, ultimele 10 închise sau anulate și rândurile de rafturi (pentru „Inventar nou”)
/// GET  /api/counts/{id}                     foaia unui inventar: rafturile, în ordinea drumului, cu ce e pe fiecare
/// POST /api/counts                          { rows: ["A", "B"] | all: true, blind }   pornește: rafturile se blochează (cele deja la inventar rămân la el)
/// POST /api/counts/{id}/locations/{code}    { products: [{ product, quantity, name?, unit? }] }   ce s-a găsit pe raft
/// GET  /api/counts/{id}/differences         ce s-ar schimba la închidere, cu ce nu e numărat
/// POST /api/counts/{id}/close               diferențele intră în stoc, rafturile se deblochează
/// POST /api/counts/{id}/cancel              rafturile se deblochează, stocul rămâne
/// </code>
/// Un inventar care nu există e 404; un pas refuzat e 422 (ProblemDetails, cu mesajul în <c>detail</c>). La o
/// numărătoare oarbă deschisă, cât era pe raft nu se trimite.
/// </summary>
[ApiController]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class StockCountsApiController(StockCountService counts, IWarehouseRepository warehouse) : ControllerBase
{
    /// <summary>Câte inventare încheiate se arată.</summary>
    private const int Recent = 10;

    [HttpGet("api/counts")]
    [ProducesResponseType<CountsResponse>(StatusCodes.Status200OK)]
    public async Task<CountsResponse> ListAsync(CancellationToken cancellationToken)
    {
        var racks = (await warehouse.LocationsAsync(cancellationToken)).Where(l => l.IsRack);

        return new CountsResponse(
            [.. (await counts.OpenAsync(cancellationToken)).Select(CountEntry.From)],
            [.. (await counts.RecentAsync(Recent, cancellationToken)).Select(CountEntry.From)],
            [.. racks.GroupBy(l => l.Row, StringComparer.Ordinal).Select(row => new CountRowEntry(row.Key, row.Count(), row.Count(StockCount.Holds)))]);
    }

    [HttpGet("api/counts/{id:int}")]
    [ProducesResponseType<CountSheetResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CountSheetResponse>> GetAsync(int id, CancellationToken cancellationToken) =>
        await counts.FindAsync(id, cancellationToken) is { } count
            ? CountSheetResponse.From(count)
            : Problem(detail: "Nu există inventarul.", statusCode: StatusCodes.Status404NotFound);

    [HttpPost("api/counts")]
    [ProducesResponseType<CountStartResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CountStartResponse>> StartAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StartCountRequest? request, CancellationToken cancellationToken)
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

            return new CountStartResponse(new CountStarted(count.Id, count.Number, count.Locations.Count));
        });
    }

    [HttpPost("api/counts/{id:int}/locations/{code}")]
    [ProducesResponseType<CountLocationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult<CountLocationResponse>> CountAsync(int id, string code, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CountRequest? request, CancellationToken cancellationToken) =>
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

            return new CountLocationResponse(CountLocationEntry.From(count, count.Location(code.Trim().ToUpperInvariant())!), count.CountedLocations, count.Locations.Count);
        });

    [HttpGet("api/counts/{id:int}/differences")]
    [ProducesResponseType<CountDifferencesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CountDifferencesResponse>> DifferencesAsync(int id, CancellationToken cancellationToken)
    {
        if (await counts.FindAsync(id, cancellationToken) is not { } count)
        {
            return Problem(detail: "Nu există inventarul.", statusCode: StatusCodes.Status404NotFound);
        }

        return new CountDifferencesResponse(
            [.. count.Differences.Select(entry => CountDifferenceEntry.From(entry.Location, entry.Line))],
            [.. count.Locations.Where(l => !l.IsCounted).Select(l => l.Code)]);
    }

    [HttpPost("api/counts/{id:int}/close")]
    [ProducesResponseType<CountSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult<CountSummaryResponse>> CloseAsync(int id, CancellationToken cancellationToken) =>
        StepAsync(async () => CountSummaryResponse.From(await counts.CloseAsync(id, cancellationToken)));

    [HttpPost("api/counts/{id:int}/cancel")]
    [ProducesResponseType<CountSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult<CountSummaryResponse>> CancelAsync(int id, CancellationToken cancellationToken) =>
        StepAsync(async () => CountSummaryResponse.From(await counts.CancelAsync(id, cancellationToken)));

    private async Task<ActionResult<T>> StepAsync<T>(Func<Task<T>> step)
    {
        try
        {
            return await step();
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

/// <summary>Inventarele în lucru, ultimele încheiate și rândurile de rafturi ale depozitului.</summary>
public sealed record CountsResponse(IReadOnlyList<CountEntry> Open, IReadOnlyList<CountEntry> Recent, IReadOnlyList<CountRowEntry> Rows);

/// <summary>
/// Un inventar, în listă: numărul, starea (cheia și numele), dacă e orb, câte rafturi are și câte sunt numărate,
/// câte diferențe are, cine și când l-a început și l-a încheiat.
/// </summary>
public sealed record CountEntry(
    int Id,
    string Number,
    string Status,
    string StatusTitle,
    bool Blind,
    int Locations,
    int Counted,
    int Differences,
    DateTimeOffset StartedAt,
    string StartedBy,
    DateTimeOffset? ClosedAt,
    string? ClosedBy)
{
    public static CountEntry From(StockCount count) => new(
        count.Id!.Value,
        count.Number,
        count.Status.Value,
        count.Status.Title,
        count.Blind,
        count.Locations.Count,
        count.CountedLocations,
        count.Differences.Count,
        count.StartedAt,
        count.StartedBy,
        count.ClosedAt,
        count.ClosedBy);
}

/// <summary>Un rând de rafturi: câte rafturi are și câte sunt deja la un inventar.</summary>
public sealed record CountRowEntry(string Row, int Racks, int Counting);

/// <summary>Foaia unui inventar: ce e în listă, plus rafturile, în ordinea drumului.</summary>
public sealed record CountSheetResponse(
    int Id,
    string Number,
    string Status,
    string StatusTitle,
    bool Blind,
    DateTimeOffset StartedAt,
    string StartedBy,
    DateTimeOffset? ClosedAt,
    string? ClosedBy,
    IReadOnlyList<CountLocationEntry> Locations)
{
    public static CountSheetResponse From(StockCount count) => new(
        count.Id!.Value,
        count.Number,
        count.Status.Value,
        count.Status.Title,
        count.Blind,
        count.StartedAt,
        count.StartedBy,
        count.ClosedAt,
        count.ClosedBy,
        [.. count.Locations.Select(location => CountLocationEntry.From(count, location))]);
}

/// <summary>Un raft al inventarului: codul, când și de cine s-a numărat (null: încă nu) și produsele.</summary>
public sealed record CountLocationEntry(string Code, DateTimeOffset? CountedAt, string? CountedBy, IReadOnlyList<CountLineEntry> Lines)
{
    public static CountLocationEntry From(StockCount count, CountLocation location)
    {
        var hidden = count.Blind && count.Status == CountStatus.Open;

        return new CountLocationEntry(
            location.Code,
            location.CountedAt,
            location.CountedBy,
            [.. location.Lines.Select(line => new CountLineEntry(
                line.ProductCode,
                line.ProductName,
                line.Unit,
                hidden ? null : Quantities.Normalized(line.Expected),
                line.Counted is { } counted ? Quantities.Normalized(counted) : null))]);
    }
}

/// <summary>Un produs de pe raft: codul, numele, unitatea, cât era (null la o numărătoare oarbă deschisă) și cât s-a găsit (null: încă nu).</summary>
public sealed record CountLineEntry(string Product, string Name, string Unit, decimal? Expected, decimal? Counted);

/// <summary>Raftul numărat și câte rafturi sunt numărate din câte.</summary>
public sealed record CountLocationResponse(CountLocationEntry Location, int Counted, int Total);

/// <summary>Ce s-ar schimba în stoc la închidere și rafturile încă nenumărate.</summary>
public sealed record CountDifferencesResponse(IReadOnlyList<CountDifferenceEntry> Differences, IReadOnlyList<string> Uncounted);

/// <summary>O diferență: raftul, produsul, cât era, cât s-a găsit și diferența.</summary>
public sealed record CountDifferenceEntry(string Location, string Product, string Name, string Unit, decimal Expected, decimal Counted, decimal Difference)
{
    public static CountDifferenceEntry From(string location, CountLine line) => new(
        location,
        line.ProductCode,
        line.ProductName,
        line.Unit,
        Quantities.Normalized(line.Expected),
        Quantities.Normalized(line.Counted ?? 0),
        Quantities.Normalized(line.Difference ?? 0));
}

/// <summary>Inventarul pornit.</summary>
public sealed record CountStartResponse(CountStarted Count);

/// <summary>Un inventar pornit: id-ul, numărul și câte rafturi are.</summary>
public sealed record CountStarted(int? Id, string Number, int Locations);

/// <summary>Inventarul, după închidere sau anulare.</summary>
public sealed record CountSummaryResponse(CountSummary Count)
{
    public static CountSummaryResponse From(StockCount count) => new(new CountSummary(count.Id, count.Number, count.Status.Value, count.Differences.Count));
}

/// <summary>Un inventar încheiat: id-ul, numărul, starea (cheia) și câte diferențe a avut.</summary>
public sealed record CountSummary(int? Id, string Number, string Status, int Differences);
