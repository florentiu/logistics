using Logistics.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Http.Controllers;

/// <summary>
/// Paginile de eroare. Un răspuns de eroare fără conținut (o adresă necunoscută, un modul oprit,
/// tokenul antiforgery lipsă, prea multe încercări de login) se face din nou aici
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

/// <summary>Ce scrie pe pagina unei erori.</summary>
public sealed record ErrorPage(int Code, string Title, string Message)
{
    public const string ViewPath = "~/Views/Errors/Error.cshtml";

    public static ErrorPage For(int code) => code switch
    {
        400 => new(code, "Cererea nu a mers", "Reîncarcă pagina și încearcă din nou."),
        403 => new(code, "Nu ai acces", "Pagina asta e doar pentru administrator."),
        404 => new(code, "Nu am găsit pagina", "Adresa nu există sau a fost mutată."),
        429 => new(code, "Prea multe încercări", "Așteaptă un minut și încearcă din nou."),
        < 500 => new(code, "Cererea nu a mers", "Încearcă din nou."),
        _ => new(code, "Ceva n-a mers", "A apărut o eroare pe server. Încearcă din nou peste câteva momente."),
    };
}

public static class ErrorPages
{
    extension(Controller controller)
    {
        /// <summary>Pagina unei erori cu mesajul ei („Comanda CMD-1 nu există.”), cu codul erorii.</summary>
        public ViewResult ErrorView(int code, string message)
        {
            var view = controller.View(ErrorPage.ViewPath, ErrorPage.For(code) with { Message = message });
            view.StatusCode = code;

            return view;
        }
    }
}
