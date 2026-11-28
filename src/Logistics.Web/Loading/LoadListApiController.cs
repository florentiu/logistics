using System.Globalization;
using Logistics.Domain.Fleet;
using Logistics.Domain.Loading;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Loading;

/// <summary>
/// <c>GET /api/loads?date=</c>: pagina Încărcare, încărcăturile planului confirmat al zilei (fără zi, cel care se
/// încarcă acum: ultimul confirmat), mașinile apoi transportatorii, fiecare cu starea lui, comenzile în ordinea
/// încărcării și cât e cules din fiecare. <c>GET /api/loads/vehicles/{mașina}?date=</c>: încărcarea 3D a unei
/// mașini. „Confirmă încărcarea” e <c>POST /api/loads/load</c> (<see cref="LoadingApiController"/>).
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class LoadListApiController(LoadingService loading, IPlanRepository plans, IFleetRepository fleet, SettingsStore settings) : ControllerBase
{
    [HttpGet("api/loads")]
    [ProducesResponseType<LoadsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<LoadsResponse> GetAsync([FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        var day = date ?? await loading.CurrentDayAsync(cancellationToken).ConfigureAwait(false);

        return await PlanAsync(day, await LoadsAsync(day, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Încărcarea 3D a unei mașini: numărul ei, încărcăturile planului (ca în <c>/api/loads</c>, pentru lista
    /// mașinilor) și ce se desenează, din aceeași citire. Fără încărcătură în plan sau fără mașina în flotă (deci
    /// fără dimensiunile ei), nu se desenează nimic. 404 dacă mașina nu e nici în flotă, nici în plan.
    /// </summary>
    [HttpGet("api/loads/vehicles/{vehicle}")]
    [ProducesResponseType<VehicleLoadResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<VehicleLoadResponse>> VehicleAsync(string vehicle, [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        var day = date ?? await loading.CurrentDayAsync(cancellationToken).ConfigureAwait(false);
        var loads = await LoadsAsync(day, cancellationToken).ConfigureAwait(false);
        var load = loads.FirstOrDefault(l => l.Key == Load.VehicleKey(vehicle));
        // cu cursă în plan, numele încărcăturii (numărul mașinii, „Mașina 7” dacă a fost scoasă din flotă); fără, din flotă
        var title = load?.Title ?? (await fleet.AllAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(v => v.Id == vehicle)?.Plate;
        if (title is null)
        {
            return Problem(detail: "Mașina nu e în flotă.", statusCode: StatusCodes.Status404NotFound);
        }

        return new VehicleLoadResponse(
            title,
            await PlanAsync(day, loads, cancellationToken).ConfigureAwait(false),
            load?.Vehicle is { } drawn
                ? LoadSceneResponse.From(load, drawn, (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Company.Name)
                : null);
    }

    private async Task<IReadOnlyList<Load>> LoadsAsync(DateOnly? day, CancellationToken cancellationToken) =>
        day is { } planDay ? await loading.LoadsAsync(planDay, cancellationToken).ConfigureAwait(false) : [];

    private async Task<LoadsResponse> PlanAsync(DateOnly? day, IReadOnlyList<Load> loads, CancellationToken cancellationToken) =>
        day is { } planDay
            ? new LoadsResponse(
                planDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                await plans.ConfirmedAtAsync(planDay, cancellationToken).ConfigureAwait(false),
                [.. loads.Select(LoadEntry.From)])
            : new LoadsResponse(null, null, []);
}

/// <summary>
/// Încărcăturile unei zile (<c>Date</c>, yyyy-MM-dd; null: niciun plan confirmat încă) și când s-a confirmat planul
/// ei (null: neconfirmat).
/// </summary>
public sealed record LoadsResponse(string? Date, DateTimeOffset? ConfirmedAt, IReadOnlyList<LoadEntry> Loads);

/// <summary>
/// O încărcătură: cheia, numele (numărul mașinii sau transportatorul), mașina (null: un transportator, fără
/// încărcare 3D), șoferul, câte comenzi și colete are, cât din volumul mașinii ocupă (0 la un transportator sau la
/// o mașină scoasă din flotă), starea (cheia, ce scrie: „2 comenzi de cules”, culoarea), câte comenzi s-au cules
/// cu lipsuri, cine și când a încărcat-o și comenzile, în ordinea încărcării.
/// </summary>
public sealed record LoadEntry(
    string Key,
    string Title,
    bool Fleet,
    string? VehicleId,
    string? Driver,
    int Orders,
    int Parcels,
    double Fill,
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
            load.Fill,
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
/// O comandă a încărcăturii: numărul, clientul, localitatea, oprirea (la mașini), câte colete, volumul (m³), cât e
/// culeasă (starea și culoarea ei) și dacă s-a cules cu lipsuri.
/// </summary>
public sealed record LoadOrderEntry(string Number, string Client, string City, int? Stop, int Parcels, double M3, string State, string Tone, bool Incomplete)
{
    public static LoadOrderEntry From(LoadOrder order) => new(
        order.Order.Number,
        order.Order.Client,
        order.Order.City,
        order.Stop,
        order.Order.Packages.Count,
        order.Order.M3,
        order.State,
        order.Tone,
        order.Pick?.IsShort == true);
}

/// <summary>
/// Încărcarea 3D a unei mașini: numărul ei (sau „Mașina 7”, dacă a fost scoasă din flotă), încărcăturile planului
/// și ce se desenează (null: mașina n-are încărcătură în plan sau nu i se mai știu dimensiunile).
/// </summary>
public sealed record VehicleLoadResponse(string Title, LoadsResponse Plan, LoadSceneResponse? Scene);
