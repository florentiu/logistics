using Logistics.Platform.Http;
using Logistics.Platform.Pages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Host.Http.Controllers;

/// <summary>
/// Paginile de eroare. Un răspuns de eroare fără conținut (o adresă necunoscută, un modul oprit,
/// tokenul antiforgery lipsă) se face din nou aici
/// (<c>UseStatusCodePagesWithReExecute</c>), la fel o excepție în afara mediului Development
/// (<c>UseExceptionHandler</c>). Pentru API, răspunsul e ProblemDetails, nu o pagină.
/// </summary>
[AllowAnonymous] // și pentru cine nu e în cont (de exemplu tokenul antiforgery lipsă la login)
[IgnoreAntiforgeryToken] // un formular respins se întoarce aici tot cu POST
public sealed class ErrorsController : Controller
{
    /// <summary>Pagina erorii; răspunsul își păstrează codul. Deschisă direct, adresa nu există.</summary>
    [Route("errors/{code:int}")]
    public IActionResult Show(int code)
    {
        var features = HttpContext.Features;
        var original = features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath ?? features.Get<IExceptionHandlerPathFeature>()?.Path;
        if (original is null)
        {
            return NotFound();
        }

        return HttpRequests.IsApi(original)
            ? Problem(statusCode: code)
            : View(ErrorPage.ViewPath, ErrorPage.For(code));
    }
}
