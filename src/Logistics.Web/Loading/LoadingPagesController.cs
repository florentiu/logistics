using System.Globalization;
using Logistics.Domain.Fleet;
using Logistics.Domain.Loading;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings;
using Logistics.Web.Http;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Loading;

/// <summary>
/// Încărcarea 3D a unei mașini (<c>/warehouse/loading/{mașina}</c>, în secțiunea Depozit), randată pe server;
/// <c>Assets/pages/load-3d.js</c> trimite „Încărcată” prin <see cref="LoadingApiController"/>. Lista
/// încărcăturilor e în aplicația React (<see cref="LoadListApiController"/>).
/// </summary>
public sealed class LoadingPagesController(LoadingService loading, IPlanRepository plans, IFleetRepository fleet, SettingsStore settings) : Controller
{
    /// <summary>
    /// Încărcarea 3D a unei mașini din planul confirmat (<c>?date=</c>, ca lista): duba cu coletele
    /// așezate, comenzile în ordinea încărcării și „Confirmă încărcarea”.
    /// </summary>
    [HttpGet("warehouse/loading/{vehicle}")]
    public async Task<IActionResult> VehicleAsync(string vehicle, CancellationToken cancellationToken)
    {
        var date = Request.AskedDay ?? await loading.CurrentDayAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Load> loads = date is { } day ? await loading.LoadsAsync(day, cancellationToken).ConfigureAwait(false) : [];
        var load = loads.FirstOrDefault(l => l.Key == Load.VehicleKey(vehicle));
        var truck = load?.Vehicle ?? (await fleet.AllAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(v => v.Id == vehicle);
        if (load is null && truck is null)
        {
            return this.ErrorView(StatusCodes.Status404NotFound, "Mașina nu e în flotă.");
        }
        var title = truck?.Plate ?? load!.Title;

        ViewData["Title"] = $"Încărcare {title}";

        return View("~/Views/Loading/Vehicle.cshtml", new VehicleLoadPage(
            vehicle,
            title,
            date,
            date is { } confirmed ? await plans.ConfirmedAtAsync(confirmed, cancellationToken).ConfigureAwait(false) : null,
            [.. loads.Where(l => l.IsFleet)],
            load,
            load?.Vehicle is { } drawn
                ? LoadResponse.From(load, drawn, (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Company.Name)
                : null));
    }

    /// <summary>
    /// Adresa veche a încărcării 3D (pagina Vehicule din Transport, <c>/vehicles?v=…</c>): duce la
    /// încărcarea mașinii, sau la listă.
    /// </summary>
    [HttpGet("vehicles")]
    public IActionResult Vehicles([FromQuery(Name = "v")] string? vehicle) =>
        LocalRedirect(string.IsNullOrEmpty(vehicle) ? "~/warehouse/loading" : $"~/warehouse/loading/{Uri.EscapeDataString(vehicle)}");
}

/// <summary>Încărcarea 3D a unei mașini.</summary>
/// <param name="VehicleId">Mașina din adresă.</param>
/// <param name="Title">Numărul ei (sau „Mașina 7”, dacă a fost scoasă din flotă).</param>
/// <param name="Date">Ziua planului (null: niciun plan confirmat încă).</param>
/// <param name="Confirmed">Când s-a confirmat planul zilei.</param>
/// <param name="Fleet">Încărcăturile mașinilor din planul zilei (lista din stânga).</param>
/// <param name="Load">Încărcătura mașinii, dacă are una în plan.</param>
/// <param name="Scene">Ce desenează 3D-ul; null fără încărcătură sau fără dimensiunile mașinii (scoasă din flotă).</param>
public sealed record VehicleLoadPage(
    string VehicleId,
    string Title,
    DateOnly? Date,
    DateTimeOffset? Confirmed,
    IReadOnlyList<Load> Fleet,
    Load? Load,
    LoadResponse? Scene)
{
    public string Day => Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";

    /// <summary>Adresa (relativă la aplicație) a încărcării 3D a unei mașini, din aceeași zi.</summary>
    public string Href(string vehicleId) =>
        $"warehouse/loading/{Uri.EscapeDataString(vehicleId)}{(Date is null ? "" : "?date=" + Day)}";
}
