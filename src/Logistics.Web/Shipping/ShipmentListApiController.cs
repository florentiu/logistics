using System.Text.Json.Serialization;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shipping;
using Logistics.Domain.Shipping.Gateway;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Shipping;

/// <summary>
/// <c>GET /api/shipments?status=&amp;q=&amp;carrier=&amp;page=</c>: lista paginii Expedieri, cele mai recente
/// întâi, câte 50 pe pagină, după stare, căutare (comandă, client sau AWB) și transportator; un filtru
/// necunoscut e ca lipsă, iar o pagină de după ultima dă ultima pagină. Cu meniul stărilor (câte expedieri
/// are fiecare, fără filtre) și, pentru fiecare expediere, ce se poate face cu ea acum.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class ShipmentListApiController(ShippingService shipping, IShipmentSearch search, PlanService planning, Gateways gateways, TimeProvider clock) : ControllerBase
{
    [HttpGet("api/shipments")]
    [ProducesResponseType<ShipmentsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ShipmentsResponse> GetAsync(
        [FromQuery] string? status,
        [FromQuery] string? q,
        [FromQuery] string? carrier,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var chosen = ShipmentStatus.TryFrom(status ?? "");
        var carriers = (await planning.SettingsAsync(cancellationToken).ConfigureAwait(false)).Rules.Carriers;
        var chosenCarrier = carrier is not null && carriers.Ids.Contains(carrier) ? carrier : "";
        var query = new ShipmentQuery { Status = chosen, Text = (q ?? "").Trim(), Carrier = chosenCarrier };

        var found = await search.CountAsync(query, cancellationToken).ConfigureAwait(false);
        var per = Pager.DefaultPerPage;
        var current = Math.Clamp(page, 1, Math.Max((found + per - 1) / per, 1));
        var rows = await search.FindAsync(query, per, (current - 1) * per, cancellationToken).ConfigureAwait(false);
        var counts = await shipping.CountsAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetLocalNow();

        return new ShipmentsResponse(
            [.. rows.Select(row => ShipmentEntry.From(row, carriers.Get(row.CarrierId), gateways, now))],
            found,
            current,
            per,
            counts.Values.Sum(),
            chosen?.Value,
            [.. Enum.GetValues<ShipmentStatus>().Select(s => new ShipmentStatusCount(s.Value, s.MenuTitle, s.Tone, counts.GetValueOrDefault(s)))],
            [.. carriers.All.Select(c => new FilterOption(c.Id, c.Name))],
            carriers.All.Any(gateways.IsAutomatic));
    }
}

/// <summary>
/// O pagină din expedieri (<c>Found</c> găsite, din <c>Total</c>), starea aleasă (null: toate), meniul
/// stărilor, transportatorii și dacă se pot întreba transportatorii unde au ajuns coletele (<c>Tracking</c>:
/// e unul cu integrare).
/// </summary>
public sealed record ShipmentsResponse(
    IReadOnlyList<ShipmentEntry> Shipments,
    int Found,
    int Page,
    int PerPage,
    int Total,
    string? Status,
    IReadOnlyList<ShipmentStatusCount> Statuses,
    IReadOnlyList<FilterOption> Carriers,
    bool Tracking);

/// <summary>O stare din meniu: cheia, numele la plural („Predate”), culoarea și câte expedieri are.</summary>
public sealed record ShipmentStatusCount(string Value, string Title, string Tone, int Count);

/// <summary>
/// O expediere: comanda, clientul și localitatea (null dacă nu mai există comanda), transportatorul,
/// coletele, AWB-ul, starea, ultima schimbare, cererea la transportator rămasă fără rezultat și ce se poate
/// face acum: acțiunea principală (<c>Action</c>; null: niciuna) și stările în care poate trece de mână.
/// </summary>
public sealed record ShipmentEntry(
    int Id,
    string OrderNumber,
    string? Client,
    string? Place,
    ShipmentCarrier Carrier,
    int Parcels,
    string? Awb,
    string? TrackingUrl,
    ShipmentState Status,
    DateTimeOffset UpdatedAt,
    ShipmentPending? Pending,
    ShipmentAction? Action,
    IReadOnlyList<ShipmentStep> Next)
{
    /// <param name="row">Rândul din bază; o stare pe care aplicația n-o cunoaște e „Anulată”.</param>
    /// <param name="carrier">Transportatorul rândului (unul șters din Setări: <see cref="Carrier.Unknown"/>).</param>
    /// <param name="gateways">Ce transportatori au integrare.</param>
    /// <param name="now">Acum: o cerere mai veche de timpul de răspuns o lămurește omul.</param>
    public static ShipmentEntry From(ShipmentRecord row, Carrier carrier, Gateways gateways, DateTimeOffset now)
    {
        var status = ShipmentStatus.TryFrom(row.Status) ?? ShipmentStatus.Cancelled;
        var unanswered = row.Pending?.IsUnanswered(now) == true;
        var automatic = gateways.IsAutomatic(carrier);
        var action = row.Pending switch
        {
            not null => unanswered ? ShipmentAction.Resolve : ShipmentAction.Waiting,
            null when status == ShipmentStatus.Ready => automatic ? ShipmentAction.Generate : ShipmentAction.Awb,
            null when automatic && !string.IsNullOrEmpty(row.Awb) => ShipmentAction.Label,
            _ => (ShipmentAction?)null,
        };

        return new ShipmentEntry(
            checked((int)row.Id),
            row.OrderNumber,
            row.Client,
            string.IsNullOrEmpty(row.City) ? null : $"{row.City}, {row.County}",
            new ShipmentCarrier(carrier.Id, carrier.Name, carrier.ColorToken),
            row.Parcels,
            row.Awb,
            row.TrackingUrl,
            new ShipmentState(status.Value, status.Title, status.Tone),
            row.UpdatedAt,
            row.Pending is { } pending ? new ShipmentPending(pending.Kind.Value, pending.Kind.Title, pending.At, unanswered) : null,
            action,
            // cât o cerere la transportator așteaptă rezultatul, starea nu se schimbă; AWB-ul îl dă doar „Generează AWB” sau „AWB”
            row.Pending is null ? [.. status.Next.Where(n => n != ShipmentStatus.Booked).Select(ShipmentStep.To)] : []);
    }
}

/// <summary>Transportatorul unei expedieri: cheia, numele și culoarea din temă (<c>carrier-2</c>).</summary>
public sealed record ShipmentCarrier(string Id, string Name, string Color);

/// <summary>Starea: cheia, numele și culoarea (accent, success, warning, danger sau neutră, "").</summary>
public sealed record ShipmentState(string Value, string Title, string Tone);

/// <summary>
/// O cerere la transportator pornită și fără rezultat (<c>book</c> sau <c>cancel</c>): când s-a cerut și
/// dacă nu mai vine un răspuns de la sine (atunci o lămurește omul, după ce verifică la transportator).
/// </summary>
public sealed record ShipmentPending(string Kind, string Title, DateTimeOffset At, bool Unanswered);

/// <summary>O stare în care poate trece de mână: cheia, ce scrie în meniu și titlul pasului.</summary>
public sealed record ShipmentStep(string Value, string Label, string Title)
{
    /// <summary>Înapoi la „De expediat” înseamnă că AWB-ul se anulează.</summary>
    public static ShipmentStep To(ShipmentStatus status) => status == ShipmentStatus.Ready
        ? new(status.Value, "Anulează AWB-ul", "De expediat (AWB anulat)")
        : new(status.Value, status.Title, status.Title);
}

/// <summary>Acțiunea principală a unei expedieri, acum.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ShipmentAction>))]
public enum ShipmentAction
{
    /// <summary>Cererea la transportator a rămas fără răspuns: o lămurește omul.</summary>
    [JsonStringEnumMemberName("resolve")]
    Resolve,

    /// <summary>Cererea la transportator încă poate primi răspuns.</summary>
    [JsonStringEnumMemberName("waiting")]
    Waiting,

    /// <summary>AWB-ul, prin integrarea transportatorului.</summary>
    [JsonStringEnumMemberName("generate")]
    Generate,

    /// <summary>AWB-ul, scris de mână.</summary>
    [JsonStringEnumMemberName("awb")]
    Awb,

    /// <summary>Eticheta PDF, de la transportator.</summary>
    [JsonStringEnumMemberName("label")]
    Label,
}
