using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Labels;
using Tms.Web.Http.Controllers;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Labels.Http;

/// <summary>
/// Foile colete: pagina în care se aleg și se corectează (<c>Assets/pages/labels.js</c>, cu
/// <see cref="ParcelsController"/>) și foile din tiplă, câte una pe colet, gata de printat.
/// </summary>
/// <remarks>
/// <code>
/// /labels/order/{nr}          toate coletele unei comenzi
/// /labels/trip/{duba}         toate coletele unei curse, în ordinea opririlor
/// /labels/parcel/{nr}/{n}     un colet (aici duce codul QR)
/// </code>
/// <c>?format=a6</c> (o foaie pe pagină, implicit) sau <c>a4</c> (4 foi A6 pe o pagină A4);
/// <c>?date=</c> ziua livrării (implicit mâine); <c>?embed=1</c> doar foile, fără bara de sus.
/// </remarks>
public sealed class LabelsPagesController(ParcelLabels labels, TimeProvider clock) : Controller
{
    private const string Print = "~/Modules/Labels/Views/Print.cshtml";

    [HttpGet("labels")]
    public IActionResult Index()
    {
        ViewData["Title"] = "Foi colete";

        return View("~/Modules/Labels/Views/Index.cshtml");
    }

    [HttpGet("labels/order/{order}")]
    public async Task<IActionResult> OrderAsync(string order, CancellationToken cancellationToken)
    {
        var sheets = await labels.ForOrderAsync(order, Request.Day(clock), cancellationToken).ConfigureAwait(false);

        return sheets is null or []
            ? this.ErrorView(StatusCodes.Status404NotFound, $"Comanda {order} nu există.")
            : Sheets($"Etichete {order}", $"Comanda {order}", sheets);
    }

    [HttpGet("labels/trip/{vehicle}")]
    public async Task<IActionResult> TripAsync(string vehicle, CancellationToken cancellationToken)
    {
        if (await labels.ForTripAsync(vehicle, Request.Day(clock), cancellationToken).ConfigureAwait(false) is not { } trip)
        {
            return this.ErrorView(StatusCodes.Status404NotFound, "Duba nu are cursă în planul de azi.");
        }
        var plate = trip.Trip.Vehicle.Plate;

        return Sheets($"Etichete {plate}", $"Cursa {plate} → {trip.Trip.Destination}", trip.Labels);
    }

    [HttpGet("labels/parcel/{order}/{n:int}")]
    public async Task<IActionResult> ParcelAsync(string order, int n, CancellationToken cancellationToken)
    {
        var sheets = await labels.ForOrderAsync(order, Request.Day(clock), cancellationToken).ConfigureAwait(false) ?? [];
        if (n < 1 || n > sheets.Count)
        {
            return this.ErrorView(StatusCodes.Status404NotFound, $"Coletul {n} al comenzii {order} nu există.");
        }
        var label = sheets[n - 1];

        return Sheets($"Colet {label.Code}", $"Colet {label.Code}", [label], Url.Content($"~/labels/order/{Uri.EscapeDataString(order)}"));
    }

    /// <summary>POST <c>{fields: {...}}</c>: foaia cu valorile din formular, fără să le salveze (previzualizarea din pagină).</summary>
    [HttpPost("labels/parcel/{order}/{n:int}/preview")]
    public async Task<IActionResult> PreviewAsync(
        string order,
        int n,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? body,
        CancellationToken cancellationToken)
    {
        var day = Request.Day(clock);
        if (await labels.PreviewAsync(order, n, day, (body as JsonObject)?["fields"] as JsonObject ?? [], cancellationToken).ConfigureAwait(false) is not { } label)
        {
            return this.ErrorView(StatusCodes.Status404NotFound, $"Coletul {n} al comenzii {order} nu există.");
        }

        return View(Print, new LabelSheets($"Colet {label.Code}", $"Colet {label.Code}", [label], "a6", Embed: true, AllLink: null, day, (Request.PathBase + Request.Path).ToString()));
    }

    private ViewResult Sheets(string title, string heading, IReadOnlyList<ParcelLabel> sheets, string? allLink = null) =>
        View(Print, new LabelSheets(
            title,
            heading,
            sheets,
            Request.Query["format"] == "a4" ? "a4" : "a6",
            Embed: Request.Query["embed"] == "1",
            allLink,
            Request.Day(clock),
            (Request.PathBase + Request.Path).ToString()));
}

/// <summary>Foile din tiplă de printat: A6 (o foaie pe pagină) sau A4 (4 foi pe pagină).</summary>
/// <param name="Title">Titlul ferestrei.</param>
/// <param name="Heading">Ce scrie în bara de sus („Comanda CMD-1”).</param>
/// <param name="Labels">Foile, în ordine.</param>
/// <param name="Format">„a6” sau „a4”.</param>
/// <param name="Embed">Doar foile, pentru previzualizarea din aplicație.</param>
/// <param name="AllLink">Adresa tuturor foilor comenzii (la un singur colet).</param>
/// <param name="Date">Ziua livrării (yyyy-MM-dd).</param>
/// <param name="Path">Adresa paginii, fără query.</param>
public sealed record LabelSheets(string Title, string Heading, IReadOnlyList<ParcelLabel> Labels, string Format, bool Embed, string? AllLink, string Date, string Path)
{
    /// <summary>Paginile de printat: câte o foaie pe pagină (A6) sau câte patru (A4).</summary>
    public IEnumerable<IReadOnlyList<ParcelLabel>> Pages => Format == "a4" ? Labels.Chunk(4) : Labels.Select(l => (IReadOnlyList<ParcelLabel>)[l]);

    /// <summary>Aceeași pagină, în alt format (cu ziua livrării).</summary>
    public string FormatLink(string format) =>
        Path + QueryString.Create([KeyValuePair.Create("date", (string?)Date), KeyValuePair.Create("format", (string?)format)]);

    /// <summary>O dată sau o oră „2026-11-18…” ca „18.11.2026” (ce nu e dată rămâne cum e).</summary>
    public static string Day(string value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : value;

    /// <summary>Un text care contează (ca în PHP: nici gol, nici „0”).</summary>
    public static bool Given(string? value) => !string.IsNullOrEmpty(value) && value != "0";

    /// <summary>Greutatea de pe foaie, cu virgulă („9,5”).</summary>
    public static string Kg(LabelValue kg) => kg.ToString().Replace('.', ',');
}
