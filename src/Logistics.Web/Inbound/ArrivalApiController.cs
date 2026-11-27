using System.Globalization;
using Logistics.Domain.Inbound;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Inbound;

/// <summary>
/// <c>GET /api/arrivals/{id}</c>: o sosire, pentru pagina de recepție: avizul, furnizorul, programarea,
/// rampa, camionul și orele lui, starea, dacă recepția se poate face acum (cât se descarcă), lămurirea
/// diferențelor și produsele, cu ce a venit din fiecare. O sosire care nu există e 404.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class ArrivalApiController(IArrivalRepository arrivals) : ControllerBase
{
    [HttpGet("api/arrivals/{id:int}")]
    [ProducesResponseType<ArrivalResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ArrivalResponse>> GetAsync(int id, CancellationToken cancellationToken)
    {
        if (await arrivals.FindAsync(id, cancellationToken).ConfigureAwait(false) is not { } arrival)
        {
            return Problem(detail: $"Sosirea {id} nu există.", statusCode: StatusCodes.Status404NotFound);
        }

        return ArrivalResponse.From(arrival);
    }
}

/// <summary>
/// O sosire: avizul, furnizorul (cu CUI), intervalul programat și ziua lui (yyyy-MM-dd), rampa, numărul
/// auto, când a ajuns la poartă, la rampă și când s-a recepționat, starea, dacă recepția se face acum
/// (<c>Open</c>: se descarcă), lămurirea diferențelor și produsele.
/// </summary>
public sealed record ArrivalResponse(
    int Id,
    string Number,
    string Supplier,
    string? SupplierCui,
    DateTimeOffset ExpectedAt,
    DateTimeOffset SlotEnd,
    string Date,
    int? Dock,
    string? Plate,
    DateTimeOffset? ArrivedAt,
    DateTimeOffset? DockedAt,
    DateTimeOffset? ReceivedAt,
    ArrivalStatusEntry Status,
    bool Open,
    ArrivalResolution? Resolved,
    IReadOnlyList<ArrivalLineEntry> Lines)
{
    public static ArrivalResponse From(Arrival arrival) => new(
        arrival.Id!.Value,
        arrival.Number,
        arrival.Supplier,
        arrival.SupplierCui,
        arrival.ExpectedAt,
        arrival.SlotEnd,
        arrival.ExpectedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        arrival.Dock,
        arrival.Plate,
        arrival.ArrivedAt,
        arrival.DockedAt,
        arrival.ReceivedAt,
        new ArrivalStatusEntry(arrival.Status.Value, arrival.Status.Title, arrival.Status.Tone),
        arrival.Status == ArrivalStatus.Unloading,
        arrival.ResolvedAt is { } at ? new ArrivalResolution(at, arrival.Resolution) : null,
        [.. arrival.Lines.Select(ArrivalLineEntry.From)]);
}

/// <summary>Starea sosirii: cheia, numele și culoarea.</summary>
public sealed record ArrivalStatusEntry(string Value, string Title, string Tone);

/// <summary>Când și cum s-au lămurit diferențele.</summary>
public sealed record ArrivalResolution(DateTimeOffset At, string Note);

/// <summary>
/// Un produs al avizului: codul, numele, unitatea, cât s-a anunțat, cât a venit (null: încă nimic) și cât e
/// deteriorat, diferența („lipsă 6 BUC, deteriorat 2 BUC”; null: niciuna) și loturile marfii bune.
/// </summary>
public sealed record ArrivalLineEntry(
    string Code,
    string Name,
    string Unit,
    decimal Expected,
    decimal? Received,
    decimal Damaged,
    string? Issue,
    IReadOnlyList<ArrivalLotEntry> Lots)
{
    public static ArrivalLineEntry From(ArrivalLine line) => new(
        line.Code,
        line.Name,
        line.Unit,
        line.Expected,
        line.Received,
        line.Damaged,
        line.HasIssue ? line.Issue() : null,
        [.. line.Lots.Select(lot => new ArrivalLotEntry(Logistics.Domain.Warehouse.Lots.Title(lot.Number, lot.Expires), lot.Quantity))]);
}

/// <summary>Un lot al marfii bune: numele („lot L-1 · exp. 01.12.2026”) și cât.</summary>
public sealed record ArrivalLotEntry(string Title, decimal Quantity);
