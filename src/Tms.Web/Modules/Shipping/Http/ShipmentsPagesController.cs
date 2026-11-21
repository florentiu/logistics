using Microsoft.AspNetCore.Mvc;
using Tms.Planning;
using Tms.Shared;
using Tms.Shipping;
using Tms.Shipping.Gateway;
using Tms.Transport;
using Tms.Web.Modules.Shipping.Infrastructure;
using Tms.Web.Shell;

namespace Tms.Web.Modules.Shipping.Http;

/// <summary>
/// Pagina Expedieri: meniul stărilor (cu câte expedieri are fiecare) și lista, cu filtre
/// (<c>?status=</c>, <c>?q=</c> comandă, client sau AWB, <c>?carrier=</c>) și paginare, randată pe
/// server (<c>Assets/pages/shipments.js</c> face pașii prin <see cref="ShipmentsApiController"/>).
/// </summary>
public sealed class ShipmentsPagesController(ShippingService shipping, ShipmentSearch search, PlanService planning, Gateways gateways, TimeProvider clock) : Controller
{
    /// <summary>Câte expedieri are o pagină.</summary>
    public const int PerPage = 50;

    [HttpGet("shipments")]
    public async Task<IActionResult> IndexAsync([FromQuery] string? status, [FromQuery] string? q, [FromQuery] string? carrier, CancellationToken cancellationToken)
    {
        var chosen = ShipmentStatus.TryFrom(status ?? "");
        var carriers = (await planning.SettingsAsync(cancellationToken).ConfigureAwait(false)).Rules.Carriers;
        var chosenCarrier = carrier is not null && carriers.Ids.Contains(carrier) ? carrier : "";
        var text = Texts.Trim(q ?? "");

        var filter = ShipmentSearch.Filter(chosen?.Value, text, chosenCarrier);
        var pager = new Pager(Pager.CurrentPage(Request), PerPage, await search.CountAsync(filter, cancellationToken).ConfigureAwait(false), Url.Content("~/shipments"), Request.Query);
        var rows = await search.RowsAsync(filter, PerPage, pager.Offset, cancellationToken).ConfigureAwait(false);

        ViewData["Title"] = "Expedieri";

        return View("~/Modules/Shipping/Views/Index.cshtml", new ShipmentsPage(
            [.. rows.Select(ShipmentRow.From)],
            pager,
            await shipping.CountsAsync(cancellationToken).ConfigureAwait(false),
            chosen,
            carriers,
            carriers.All.ToDictionary(c => c.Id, gateways.IsAutomatic),
            text,
            chosenCarrier,
            clock.GetLocalNow()));
    }
}

/// <summary>
/// O expediere din listă, cu clientul și localitatea comenzii (dacă mai există comanda). O stare
/// necunoscută e „Anulată”, ca în PHP.
/// </summary>
public sealed record ShipmentRow(
    int Id,
    string OrderNumber,
    string? Client,
    string? City,
    string? County,
    string CarrierId,
    int Parcels,
    string? Awb,
    string? TrackingUrl,
    ShipmentStatus Status,
    DateTime UpdatedAt,
    CarrierRequest? Pending = null)
{
    public static ShipmentRow From(Row row) => new(
        row.GetInt32("id"),
        row.GetString("order_number"),
        row.GetStringOrNull("client"),
        row.GetStringOrNull("city"),
        row.GetStringOrNull("county"),
        row.GetString("carrier_id"),
        row.GetInt32("parcels"),
        row.GetStringOrNull("awb"),
        row.GetStringOrNull("tracking_url"),
        ShipmentStatus.TryFrom(row.GetString("status")) ?? ShipmentStatus.Cancelled,
        row.GetDateTime("updated_at"),
        DbShipmentRepository.PendingFrom(row));

    /// <summary>Localitatea, cu județul („Cluj-Napoca, Cluj”), sau nimic.</summary>
    public string? Place => !string.IsNullOrEmpty(City) && City != "0" ? $"{City}, {County}" : null;
}

/// <summary>Pagina Expedieri.</summary>
/// <param name="Rows">Expedierile paginii, cele mai recente întâi.</param>
/// <param name="Pager">Paginarea.</param>
/// <param name="Counts">Stare → câte expedieri (toate, fără filtre).</param>
/// <param name="Status">Starea aleasă, sau null (toate).</param>
/// <param name="Carriers">Transportatorii din Setări.</param>
/// <param name="Automatic">Transportator → are integrare (AWB generat, etichetă, stări prin API).</param>
/// <param name="Query">Ce s-a căutat.</param>
/// <param name="Carrier">Transportatorul ales („” = toți).</param>
/// <param name="Now">Acum: o cerere către transportator mai veche de timpul de răspuns se lămurește de mână.</param>
public sealed record ShipmentsPage(
    IReadOnlyList<ShipmentRow> Rows,
    Pager Pager,
    IReadOnlyDictionary<ShipmentStatus, int> Counts,
    ShipmentStatus? Status,
    Carriers Carriers,
    IReadOnlyDictionary<string, bool> Automatic,
    string Query,
    string Carrier,
    DateTimeOffset Now)
{
    /// <summary>Câte expedieri sunt, cu totul.</summary>
    public int Total => Counts.Values.Sum();

    /// <summary>E vreun transportator cu integrare (butonul „Actualizează stările”)?</summary>
    public bool AnyAutomatic => Automatic.Values.Any(a => a);

    public bool IsAutomatic(string carrierId) => Automatic.GetValueOrDefault(carrierId);

    /// <summary>Rândul are o cerere către transportator al cărei rezultat nu mai vine de la sine: o lămurește omul.</summary>
    public bool IsUnanswered(ShipmentRow row) => row.Pending?.IsUnanswered(Now) == true;

    /// <summary>Adresa listei cu starea și, opțional, căutarea și transportatorul.</summary>
    public string Link(ShipmentStatus? status, bool keepFilters = true) =>
        "shipments" + QueryString.Create(
            new[] { ("status", status?.Value ?? ""), ("q", keepFilters ? Query : ""), ("carrier", keepFilters ? Carrier : "") }
                .Where(p => p.Item2.Length > 0)
                .Select(p => KeyValuePair.Create(p.Item1, (string?)p.Item2)));

    /// <summary>În ce stări se poate trece de mână (AWB-ul îl dă doar „Generează AWB” sau „AWB”).</summary>
    public static IEnumerable<ShipmentStatus> Next(ShipmentStatus status) => status.Next.Where(n => n != ShipmentStatus.Booked);
}
