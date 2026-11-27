namespace Logistics.Web.Accounts;

/// <summary>
/// Apărarea sesiunii de cererile venite de pe alte pagini (CSRF): o cerere care schimbă ceva (nu GET,
/// HEAD, OPTIONS) făcută cu sesiunea cuiva trebuie să aibă <c>Origin</c>-ul aplicației
/// (<see cref="Frontend"/>), pe care îl pune browserul și nicio pagină nu-l poate schimba; altfel e
/// refuzată (403), fără să se facă nimic. O cerere fără sesiune (webhook-urile, butonul de intrare) nu
/// are ce apăra. Cookie-ul sesiunii e și <c>SameSite=Strict</c> (<see cref="SessionCookie"/>): de pe
/// alt site nici nu pleacă.
/// </summary>
public static class FrontendOrigin
{
    /// <summary>Ce află omul (<c>detail</c>) când o cerere e refuzată.</summary>
    public const string Refused = "Cererea nu vine din aplicație. Deschide aplicația și încearcă din nou.";

    extension(WebApplication app)
    {
        /// <summary>Regula, după autentificare (cine e în cont) și înainte de rute.</summary>
        public WebApplication UseFrontendOrigin()
        {
            var frontend = app.Services.GetRequiredService<Frontend>();
            var problems = app.Services.GetRequiredService<IProblemDetailsService>();
            app.Use(async (context, next) =>
            {
                if (Changes(context.Request) && context.User.Identity?.IsAuthenticated == true && !frontend.Sent(context.Request))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await problems.WriteAsync(new ProblemDetailsContext
                    {
                        HttpContext = context,
                        ProblemDetails = { Status = StatusCodes.Status403Forbidden, Detail = Refused },
                    }).ConfigureAwait(false);

                    return;
                }

                await next(context).ConfigureAwait(false);
            });

            return app;
        }
    }

    private static bool Changes(HttpRequest request) =>
        !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method));
}
