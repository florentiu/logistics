using Logistics.Web.Modules;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Http.Controllers;

/// <summary>
/// Pagina principală (/): a primului modul pornit care are una (panoul planificării). Dacă niciun
/// modul pornit nu are, duce la prima pagină din navigare, iar fără nicio pagină la Setări.
/// </summary>
public sealed class HomeController(EnabledModules modules) : Controller
{
    public const string Title = "Panou principal";

    [HttpGet("")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken)
    {
        if (await modules.HomeAsync(cancellationToken).ConfigureAwait(false) is { } home)
        {
            ViewData["Title"] = Title;

            return View(home);
        }

        var first = (await Navigation.ForAsync(modules, cancellationToken).ConfigureAwait(false)).FirstPage;

        return Redirect(Url.Content("~/" + (first?.Url ?? "settings")));
    }
}
