using Microsoft.AspNetCore.Mvc;

namespace Logistics.Platform.Pages;

/// <summary>Ce scrie pe pagina unei erori.</summary>
public sealed record ErrorPage(int Code, string Title, string Message)
{
    public const string ViewPath = "~/Views/Errors/Error.cshtml";

    public static ErrorPage For(int code) => code switch
    {
        400 => new(code, "Cererea nu a mers", "Reîncarcă pagina și încearcă din nou."),
        403 => new(code, "Nu ai acces", "Pagina asta e doar pentru administrator."),
        404 => new(code, "Nu am găsit pagina", "Adresa nu există sau a fost mutată."),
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
