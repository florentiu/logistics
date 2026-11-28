using Logistics.Domain.Labels;
using Logistics.Web.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Labels;

/// <summary>
/// <code>
/// GET    /api/parcels                         coletele din planul de azi, grupate pe transport
/// GET    /api/parcels/{comanda}/{n}           câmpurile foii (valoarea de acum + cea automată)
/// PUT    /api/parcels/{comanda}/{n}           salvează corecturile ({fields: {cheie: valoare}})
/// DELETE /api/parcels/{comanda}/{n}           revine la datele automate
/// POST   /api/parcels/{comanda}/{n}/preview   foaia cu valorile din formular, fără să le salveze
/// GET    /api/parcels/{comanda}/sheets        foile tuturor coletelor comenzii
/// GET    /api/parcels/{comanda}/{n}/sheet     foaia unui colet (aici duce codul QR)
/// GET    /api/parcels/trips/{duba}/sheets     foile unei curse, în ordinea opririlor
/// </code>
/// Ziua livrării de pe foi: <c>?date=yyyy-MM-dd</c>, implicit mâine.
/// </summary>
[ApiController]
public sealed class ParcelsController(ParcelList parcels, ParcelLabels labels, TimeProvider clock) : ControllerBase
{
    [HttpGet("api/parcels")]
    public async Task<ParcelGroupsResponse> IndexAsync(CancellationToken cancellationToken) => new(await parcels.GroupsAsync(cancellationToken));

    [HttpGet("api/parcels/{order}/{n:int}")]
    [ProducesResponseType<LabelFields>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ShowAsync(string order, int n, [FromQuery] DateOnly? date, CancellationToken cancellationToken) =>
        await labels.FieldsAsync(order, n, Day(date), cancellationToken) is { } fields
            ? Ok(fields)
            : Problem(detail: "Coletul nu există.", statusCode: StatusCodes.Status404NotFound);

    [HttpPut("api/parcels/{order}/{n:int}")]
    [ProducesResponseType<LabelFields>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateAsync(
        string order,
        int n,
        [FromQuery] DateOnly? date,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CorrectionRequest? request,
        CancellationToken cancellationToken)
    {
        var form = CorrectionForm.Submit(request?.Fields ?? new Dictionary<string, string>());
        if (!form.IsValid)
        {
            return this.FieldErrors("Verifică câmpurile marcate.", form.Errors);
        }
        await labels.SaveAsync(order, n, Day(date), form.Values, cancellationToken);

        return await ShowAsync(order, n, date, cancellationToken);
    }

    [HttpDelete("api/parcels/{order}/{n:int}")]
    [ProducesResponseType<LabelFields>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ResetAsync(string order, int n, [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        await labels.ResetAsync(order, n, Day(date), cancellationToken);

        return await ShowAsync(order, n, date, cancellationToken);
    }

    [HttpPost("api/parcels/{order}/{n:int}/preview")]
    [ProducesResponseType<ParcelSheet>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PreviewAsync(
        string order,
        int n,
        [FromQuery] DateOnly? date,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CorrectionRequest? request,
        CancellationToken cancellationToken) =>
        await labels.PreviewAsync(order, n, Day(date), request?.Fields ?? new Dictionary<string, string>(), cancellationToken) is { } label
            ? Ok(ParcelSheet.From(label))
            : Problem(detail: $"Coletul {n} al comenzii {order} nu există.", statusCode: StatusCodes.Status404NotFound);

    [HttpGet("api/parcels/{order}/sheets")]
    [ProducesResponseType<ParcelSheetsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> OrderSheetsAsync(string order, [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        var day = Day(date);

        return await labels.ForOrderAsync(order, day, cancellationToken) is { Count: > 0 } sheets
            ? Ok(new ParcelSheetsResponse($"Comanda {order}", day, [.. sheets.Select(ParcelSheet.From)]))
            : Problem(detail: $"Comanda {order} nu există.", statusCode: StatusCodes.Status404NotFound);
    }

    [HttpGet("api/parcels/{order}/{n:int}/sheet")]
    [ProducesResponseType<ParcelSheetsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ParcelSheetAsync(string order, int n, [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        var day = Day(date);
        var sheets = await labels.ForOrderAsync(order, day, cancellationToken) ?? [];
        if (n < 1 || n > sheets.Count)
        {
            return Problem(detail: $"Coletul {n} al comenzii {order} nu există.", statusCode: StatusCodes.Status404NotFound);
        }
        var label = sheets[n - 1];

        return Ok(new ParcelSheetsResponse($"Colet {label.Code}", day, [ParcelSheet.From(label)]));
    }

    [HttpGet("api/parcels/trips/{vehicle}/sheets")]
    [ProducesResponseType<ParcelSheetsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TripSheetsAsync(string vehicle, [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        var day = Day(date);
        if (await labels.ForTripAsync(vehicle, day, cancellationToken) is not { } trip)
        {
            return Problem(detail: "Duba nu are cursă în planul de azi.", statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(new ParcelSheetsResponse($"Cursa {trip.Trip.Vehicle.Plate} → {trip.Trip.Destination}", day, [.. trip.Labels.Select(ParcelSheet.From)]));
    }

    // ziua livrării de pe foi: cea cerută, altfel mâine (ziua României)
    private DateOnly Day(DateOnly? date) => date ?? DateOnly.FromDateTime(clock.GetLocalNow().DateTime).AddDays(1);
}

/// <summary>Câmpurile unei foi, cum le-a scris omul: cheia din <see cref="LabelField"/> → text.</summary>
public sealed record CorrectionRequest(IReadOnlyDictionary<string, string>? Fields);
