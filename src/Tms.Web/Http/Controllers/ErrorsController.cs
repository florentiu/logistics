using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Tms.Web.Infrastructure;

namespace Tms.Web.Http.Controllers;

/// <summary>
/// Paginile de eroare (în Laravel: <c>resources/views/errors</c>). Un răspuns de eroare fără
/// conținut (o adresă necunoscută, un modul oprit, tokenul CSRF expirat, prea multe încercări
/// de login) se face din nou aici (<c>UseStatusCodePagesWithReExecute</c>), la fel o excepție
/// (<c>UseExceptionHandler</c>, când <see cref="ErrorPage.DebugSetting"/> e oprit). Pentru
/// JavaScript și API răspunsul rămâne fără pagină.
/// </summary>
[AllowAnonymous] // și pentru cine nu e în cont (de exemplu tokenul expirat la login)
[IgnoreAntiforgeryToken] // un formular respins se întoarce aici tot cu POST
public sealed class ErrorsController : Controller
{
    /// <summary>Pagina erorii; răspunsul își păstrează codul. Deschisă direct, adresa nu există.</summary>
    [Route("errors/{code:int}")]
    public IActionResult Show(int code)
    {
        var features = HttpContext.Features;
        if (features.Get<IStatusCodeReExecuteFeature>() is null && features.Get<IExceptionHandlerPathFeature>() is null)
        {
            return NotFound();
        }

        if (Request.WantsJson)
        {
            // fără pagină, nici a doua oară (după o excepție, răspunsul gol ar ajunge la paginile de stare)
            features.Get<IStatusCodePagesFeature>()?.Enabled = false;

            return StatusCode(code);
        }

        return View("~/Views/Errors/Error.cshtml", ErrorPage.For(code));
    }
}

/// <summary>Ce scrie pe pagina unei erori.</summary>
public sealed record ErrorPage(int Code, string Title, string Message)
{
    /// <summary>
    /// Excepțiile se văd întregi (în Laravel: <c>APP_DEBUG</c>): local pornit; la o instalare
    /// oprit, deci o excepție arată pagina „Ceva n-a mers” (<c>Tms__Debug</c>).
    /// </summary>
    public const string DebugSetting = "Tms:Debug";

    public static ErrorPage For(int code) => code switch
    {
        403 => new(code, "Nu ai acces", "Pagina asta e doar pentru administrator."),
        404 => new(code, "Nu am găsit pagina", "Adresa nu există sau a fost mutată."),
        419 => new(code, "Pagina a expirat", "Reîncarcă pagina și încearcă din nou."),
        429 => new(code, "Prea multe încercări", "Așteaptă un minut și încearcă din nou."),
        < 500 => new(code, "Cererea nu a mers", "Încearcă din nou."),
        _ => new(code, "Ceva n-a mers", "A apărut o eroare pe server. Încearcă din nou peste câteva momente."),
    };
}
