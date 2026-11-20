using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Tms.Geo;
using Tms.Planning;
using Tms.Shared;
using Tms.Transport;
using Tms.Web.Infrastructure;
using Tms.Web.Modules.Orders.Infrastructure;
using Tms.Web.Shell;

namespace Tms.Web.Modules.Orders.Http;

/// <summary>
/// Pagina Comenzi: tabelul cu filtre (ziua, căutarea, zona, transportul) și paginare, randat pe
/// server (<c>Assets/pages/orders.js</c> doar trimite filtrele).
/// </summary>
public sealed class OrdersPagesController(
    PlanService planning,
    TransportLookup transports,
    OrderSearch search,
    EnabledModules modules,
    TimeProvider clock) : Controller
{
    /// <summary>Câte comenzi pe pagină se pot alege; prima e cea implicită.</summary>
    public static IReadOnlyList<int> PerPageChoices { get; } = [20, 50, 100];

    [HttpGet("orders")]
    public async Task<IActionResult> IndexAsync(
        [FromQuery] string? q,
        [FromQuery] string? zone,
        [FromQuery] string? method,
        [FromQuery(Name = "per_page")] string? perPage,
        CancellationToken cancellationToken)
    {
        // metoda de transport nu e o coloană: o dă planul de azi sau planurile confirmate
        var day = await planning.PlanAsync(cancellationToken).ConfigureAwait(false);
        var methods = OrderTransport.Filters(day.Settings.Rules.Carriers);

        var date = Request.DayOrToday(clock);
        var text = Texts.Trim(q ?? "");
        var chosenZone = zone is not null && Locations.Zones.ContainsKey(zone) ? zone : "";
        var chosenMethod = method is not null && methods.ContainsKey(method) ? method : "";
        var per = int.TryParse(perPage, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) && PerPageChoices.Contains(n) ? n : PerPageChoices[0];

        IReadOnlyCollection<string>? numbers = null;
        if (chosenMethod.Length > 0)
        {
            var found = await transports.NumbersWithAsync(day, chosenMethod, cancellationToken).ConfigureAwait(false);
            numbers = found.Count > 0 ? found : [""]; // niciuna: nicio comandă
        }
        var filter = OrderSearch.Filter(date, text, chosenZone, numbers);

        var totals = await search.TotalsAsync(filter, cancellationToken).ConfigureAwait(false);
        var pager = new Pager(Pager.CurrentPage(Request), per, totals.Orders, Url.Content("~/orders"), Request.Query);
        var rows = await search.RowsAsync(filter, "received_at DESC, id DESC", per, offset: pager.Offset, cancellationToken: cancellationToken).ConfigureAwait(false);
        IReadOnlyList<OrderRow> orders = [.. rows.Select(OrderRow.From)];

        ViewData["Title"] = "Comenzi";

        return View("~/Modules/Orders/Views/Index.cshtml", new OrdersPage(
            orders,
            pager,
            totals,
            await transports.FindAsync(day, [.. orders.Select(o => o.Number)], cancellationToken).ConfigureAwait(false),
            methods,
            new OrderFilters(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), text, chosenZone, chosenMethod, per),
            await modules.IsEnabledAsync("labels", cancellationToken).ConfigureAwait(false)));
    }
}

/// <summary>Un rând din tabelul Comenzi: numărul, ora primirii („14:05”), clientul, localitatea, zona, coletele și volumul (m³).</summary>
public sealed record OrderRow(string Number, string Time, string Client, string City, string County, string Zone, int Parcels, double VolumeM3)
{
    public static OrderRow From(Row row) => new(
        row.GetString("number"),
        row.GetDateTime("received_at").ToString("HH:mm", CultureInfo.InvariantCulture),
        row.GetString("client"),
        row.GetString("city"),
        row.GetString("county"),
        row.GetString("zone"),
        row.GetInt32("parcels"),
        row.GetDouble("volume_m3"));
}

/// <summary>Filtrele alese (cele greșite sunt ca lipsă).</summary>
public sealed record OrderFilters(string Date, string Query, string Zone, string Method, int PerPage);

/// <summary>Pagina Comenzi.</summary>
/// <param name="Orders">Comenzile paginii, cele mai noi întâi.</param>
/// <param name="Pager">Paginarea.</param>
/// <param name="Totals">Toate comenzile filtrate (toate paginile).</param>
/// <param name="Transport">Număr → cu ce pleacă.</param>
/// <param name="Methods">Transporturile din filtru: cheie → nume.</param>
/// <param name="Filters">Filtrele alese.</param>
/// <param name="Labels">E pornit modulul Etichete (linkul spre foile coletelor)?</param>
public sealed record OrdersPage(
    IReadOnlyList<OrderRow> Orders,
    Pager Pager,
    OrderTotals Totals,
    IReadOnlyDictionary<string, OrderTransport> Transport,
    IReadOnlyDictionary<string, string> Methods,
    OrderFilters Filters,
    bool Labels)
{
    /// <summary>Al câtelea rând e primul din pagină (0 dacă nu e niciunul).</summary>
    public long From => Totals.Orders > 0 ? Pager.Offset + 1 : 0;

    /// <summary>Al câtelea rând e ultimul din pagină.</summary>
    public long To => Math.Min((long)Pager.Page * Pager.PerPage, Totals.Orders);
}
