using System.Globalization;
using Logistics.Loading;
using Logistics.Planning;
using Logistics.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Modules.Loading.Http;

/// <summary>
/// Pagina Încărcare (în secțiunea Depozit): încărcăturile unui plan confirmat, mașinile apoi
/// transportatorii (<c>?date=</c>; implicit cel care se încarcă acum, ultimul confirmat).
/// <c>Assets/pages/loading.js</c> trimite „Încărcată” prin <see cref="LoadingApiController"/>.
/// </summary>
public sealed class LoadingPagesController(LoadingService loading, IPlanRepository plans) : Controller
{
    [HttpGet("warehouse/loading")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken)
    {
        var date = Request.AskedDay ?? await loading.CurrentDayAsync(cancellationToken).ConfigureAwait(false);

        ViewData["Title"] = "Încărcare";

        return View("~/Modules/Loading/Views/Index.cshtml", date is { } day
            ? new LoadingPage(
                day,
                await plans.ConfirmedAtAsync(day, cancellationToken).ConfigureAwait(false),
                await loading.LoadsAsync(day, cancellationToken).ConfigureAwait(false))
            : new LoadingPage(null, null, []));
    }
}

/// <summary>Pagina Încărcare.</summary>
/// <param name="Date">Ziua planului (null: niciun plan confirmat încă).</param>
/// <param name="Confirmed">Când s-a confirmat planul zilei.</param>
/// <param name="Loads">Mașinile, apoi transportatorii.</param>
public sealed record LoadingPage(DateOnly? Date, DateTimeOffset? Confirmed, IReadOnlyList<Load> Loads)
{
    public string Day => Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";

    /// <summary>Câte încărcături au plecat.</summary>
    public int Loaded => Loads.Count(l => l.Status == LoadStatus.Loaded);
}
