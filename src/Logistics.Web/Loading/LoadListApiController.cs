using System.Globalization;
using Logistics.Domain.Loading;
using Logistics.Domain.Planning;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Loading;

/// <summary>
/// <c>GET /api/loads?date=</c>: pagina Încărcare, încărcăturile planului confirmat al zilei (fără zi, cel care se
/// încarcă acum: ultimul confirmat), mașinile apoi transportatorii, fiecare cu starea lui, comenzile în ordinea
/// încărcării și cât e cules din fiecare. „Confirmă încărcarea” e <c>POST /api/loads/load</c>
/// (<see cref="LoadingApiController"/>).
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class LoadListApiController(LoadingService loading, IPlanRepository plans) : ControllerBase
{
    [HttpGet("api/loads")]
    [ProducesResponseType<LoadsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<LoadsResponse> GetAsync([FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        if ((date ?? await loading.CurrentDayAsync(cancellationToken).ConfigureAwait(false)) is not { } day)
        {
            return new LoadsResponse(null, null, []);
        }

        return new LoadsResponse(
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            await plans.ConfirmedAtAsync(day, cancellationToken).ConfigureAwait(false),
            [.. (await loading.LoadsAsync(day, cancellationToken).ConfigureAwait(false)).Select(LoadEntry.From)]);
    }
}

/// <summary>
/// Încărcăturile unei zile (<c>Date</c>, yyyy-MM-dd; null: niciun plan confirmat încă) și când s-a confirmat planul
/// ei (null: neconfirmat).
/// </summary>
public sealed record LoadsResponse(string? Date, DateTimeOffset? ConfirmedAt, IReadOnlyList<LoadEntry> Loads);

/// <summary>
/// O încărcătură: cheia, numele (numărul mașinii sau transportatorul), mașina (null: un transportator, fără
/// încărcare 3D), șoferul, câte comenzi și colete are, starea (cheia, ce scrie: „2 comenzi de cules”, culoarea),
/// câte comenzi s-au cules cu lipsuri, cine și când a încărcat-o și comenzile, în ordinea încărcării.
/// </summary>
public sealed record LoadEntry(
    string Key,
    string Title,
    bool Fleet,
    string? VehicleId,
    string? Driver,
    int Orders,
    int Parcels,
    string Status,
    string StatusTitle,
    string Tone,
    int IncompleteOrders,
    LoadDone? Loaded,
    IReadOnlyList<LoadOrderEntry> Rows)
{
    public static LoadEntry From(Load load)
    {
        var waiting = load.Status == LoadStatus.Picking ? load.Waiting.Count : 0;

        return new LoadEntry(
            load.Key,
            load.Title,
            load.IsFleet,
            load.VehicleId,
            string.IsNullOrEmpty(load.Vehicle?.Driver) ? null : load.Vehicle.Driver,
            load.Orders.Count,
            load.Parcels,
            load.Status.Value,
            waiting switch { 0 => load.Status.Title, 1 => "O comandă de cules", _ => $"{waiting} comenzi de cules" },
            load.Status.Tone,
            load.Orders.Count(o => o.Pick?.IsShort == true),
            load.Loaded is { } loaded ? new LoadDone(loaded.At, loaded.By) : null,
            [.. load.Orders.Select(LoadOrderEntry.From)]);
    }
}

/// <summary>Când și cine a încărcat.</summary>
public sealed record LoadDone(DateTimeOffset At, string By);

/// <summary>
/// O comandă a încărcăturii: numărul, clientul, localitatea, oprirea (la mașini), câte colete, cât e culeasă
/// (starea și culoarea ei) și dacă s-a cules cu lipsuri.
/// </summary>
public sealed record LoadOrderEntry(string Number, string Client, string City, int? Stop, int Parcels, string State, string Tone, bool Incomplete)
{
    public static LoadOrderEntry From(LoadOrder order) => new(
        order.Order.Number,
        order.Order.Client,
        order.Order.City,
        order.Stop,
        order.Order.Packages.Count,
        order.State,
        order.Tone,
        order.Pick?.IsShort == true);
}
