using System.Globalization;
using Logistics.Domain.Geo;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings.Transport;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Orders;

/// <summary>
/// <c>GET /api/orders/day?date=&amp;q=&amp;zone=&amp;method=&amp;perPage=&amp;page=</c>: comenzile zilei (fără
/// zi, azi), cele mai noi întâi, câte 20, 50 sau 100 pe pagină, după căutare (număr, client, localitate),
/// zonă și transport (al planului de azi sau al planurilor confirmate); un filtru necunoscut e ca lipsă,
/// iar o pagină de după ultima dă ultima pagină. Cu totalurile filtrate și ce se poate alege în filtre.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class OrdersDayApiController(PlanService planning, TransportLookup transports, IOrderSearch search, TimeProvider clock) : ControllerBase
{
    /// <summary>Câte comenzi pe pagină se pot alege; prima e cea implicită.</summary>
    public static IReadOnlyList<int> PerPageChoices { get; } = [20, 50, 100];

    [HttpGet("api/orders/day")]
    [ProducesResponseType<OrdersResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<OrdersResponse> GetAsync(
        [FromQuery] DateOnly? date,
        [FromQuery] string? q,
        [FromQuery] string? zone,
        [FromQuery] string? method,
        [FromQuery] int? perPage,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default)
    {
        // metoda de transport nu e o coloană: o dă planul de azi sau planurile confirmate
        var day = await planning.PlanAsync(cancellationToken).ConfigureAwait(false);
        var methods = OrderTransport.Filters(day.Settings.Rules.Carriers);
        var chosenDay = date ?? DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var chosenZone = zone is not null && Locations.Zones.ContainsKey(zone) ? zone : "";
        var chosenMethod = method is not null && methods.ContainsKey(method) ? method : "";
        var per = perPage is { } n && PerPageChoices.Contains(n) ? n : PerPageChoices[0];

        IReadOnlyCollection<string>? numbers = null;
        if (chosenMethod.Length > 0)
        {
            var found = await transports.NumbersWithAsync(day, chosenMethod, cancellationToken).ConfigureAwait(false);
            numbers = found.Count > 0 ? found : [""]; // niciuna: nicio comandă
        }
        var query = new OrderQuery { Day = chosenDay, Text = (q ?? "").Trim(), Zone = chosenZone, Numbers = numbers };

        var totals = await search.TotalsAsync(query, cancellationToken).ConfigureAwait(false);
        var current = Math.Clamp(page, 1, Math.Max((totals.Orders + per - 1) / per, 1));
        var orders = await search.FindAsync(query, OrderSort.Newest, per, offset: (current - 1) * per, cancellationToken: cancellationToken).ConfigureAwait(false);
        var transport = await transports.FindAsync(day, [.. orders.Select(o => o.Number)], cancellationToken).ConfigureAwait(false);

        return new OrdersResponse(
            chosenDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            [.. orders.Select(o => OrderEntry.From(o, transport[o.Number]))],
            totals.Orders,
            totals.Parcels,
            totals.VolumeM3,
            current,
            per,
            PerPageChoices,
            [.. Locations.Zones.Select(z => new FilterOption(z.Key, z.Value))],
            [.. methods.Select(m => new FilterOption(m.Key, m.Value))]);
    }
}

/// <summary>
/// O pagină din comenzile zilei (<c>date</c>, yyyy-MM-dd), cu totalurile tuturor celor filtrate (comenzi,
/// colete, m³) și ce se poate alege: câte pe pagină, zonele, transporturile.
/// </summary>
public sealed record OrdersResponse(
    string Date,
    IReadOnlyList<OrderEntry> Orders,
    int Found,
    long Parcels,
    double VolumeM3,
    int Page,
    int PerPage,
    IReadOnlyList<int> PerPageChoices,
    IReadOnlyList<FilterOption> Zones,
    IReadOnlyList<FilterOption> Methods);

/// <summary>O comandă: numărul, când a intrat (ora României), clientul și locul, zona, coletele, volumul și cum pleacă.</summary>
public sealed record OrderEntry(
    string Number,
    DateTimeOffset ReceivedAt,
    string Client,
    string City,
    string County,
    string Zone,
    string ZoneName,
    int Parcels,
    double VolumeM3,
    OrderTransportEntry Transport)
{
    public static OrderEntry From(OrderRecord order, OrderTransport transport) => new(
        order.Number,
        order.ReceivedAt,
        order.Client,
        order.City,
        order.County,
        order.Zone,
        Locations.Zones.GetValueOrDefault(order.Zone) ?? order.Zone,
        order.Parcels,
        order.VolumeM3,
        OrderTransportEntry.From(transport));
}

/// <summary>
/// Cum pleacă o comandă: cheia (<c>flota</c>, transportatorul, <c>maine</c>; null: nu se știe), numele,
/// culoarea din temă (<c>--app-flota</c>, <c>--app-carrier-2</c> …), dacă e pentru mâine și de ce.
/// </summary>
public sealed record OrderTransportEntry(string? Key, string Label, string? Color, bool Tomorrow, string Reason)
{
    public static OrderTransportEntry From(OrderTransport transport) =>
        new(transport.Key, transport.Label, transport.ColorToken, transport.IsTomorrow, transport.Reason);
}

/// <summary>O alegere dintr-un filtru: cheia din adresă și numele.</summary>
public sealed record FilterOption(string Value, string Title);
