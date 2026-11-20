using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Tms.Web.Infrastructure;

namespace Tms.Web.Accounts;

/// <summary>
/// Sesiunea: un cookie de autentificare, ca sesiunea din Laravel. Fără „Ține-mă minte”
/// expiră după 2 ore fără nicio cerere (<c>SESSION_LIFETIME</c>; rămâne și după ce se
/// închide browserul, ca în Laravel). Cu „Ține-mă minte” ține 400 de zile, cât cookie-ul de
/// „remember” din Laravel, sau până la o ieșire din cont, de pe orice dispozitiv.
/// </summary>
public static class SessionCookie
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(120);

    public static readonly TimeSpan RememberFor = TimeSpan.FromDays(400);

    /// <summary>Mesajul pentru API când nu e nimeni autentificat (paginile duc la login).</summary>
    public const string Expired = "Sesiunea a expirat. Autentifică-te din nou.";

    public static void Configure(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = "tms_session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.LoginPath = "/login";
        options.LogoutPath = "/logout";
        options.ExpireTimeSpan = Lifetime;
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = ValidateAsync;
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.WantsJson)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;

                return context.Response.WriteAsJsonAsync(new { error = Expired });
            }
            context.Response.Redirect(context.RedirectUri);

            return Task.CompletedTask;
        };
        // autentificat, dar fără voie (Permissions): 403, nu o redirecționare
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;

            return context.Request.WantsJson
                ? context.Response.WriteAsJsonAsync(new { error = Permissions.AdminOnly })
                : Task.CompletedTask;
        };
    }

    /// <summary>Proprietățile cookie-ului la intrare.</summary>
    public static AuthenticationProperties Properties(bool remember, DateTimeOffset now) => remember
        ? new AuthenticationProperties { IsPersistent = true, IssuedUtc = now, ExpiresUtc = now + RememberFor, AllowRefresh = false }
        : new AuthenticationProperties { IsPersistent = true };

    /// <summary>
    /// La fiecare cerere: utilizatorul se citește din bază (un cont șters iese din aplicație,
    /// un rol schimbat se vede imediat). Un cookie „ținut minte” mai e bun doar cât tokenul
    /// lui e cel din bază: la ieșirea din cont tokenul se schimbă.
    /// </summary>
    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<User>>();
        var principal = context.Principal;
        var user = principal is null ? null : await users.GetUserAsync(principal).ConfigureAwait(false);
        var remembered = principal?.FindFirstValue(UserClaims.RememberToken);
        if (user is null || (remembered is not null && remembered != user.RememberToken))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme).ConfigureAwait(false);

            return;
        }

        context.ReplacePrincipal(UserClaims.Principal(user, remembered));
        // fără „Ține-mă minte”, fiecare cerere mută expirarea cu încă 2 ore (ca sesiunea din Laravel)
        context.ShouldRenew = remembered is null;
        CurrentUser.Set(context.HttpContext, user);
    }
}
