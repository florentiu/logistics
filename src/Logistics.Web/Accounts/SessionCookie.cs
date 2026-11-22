using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace Logistics.Web.Accounts;

/// <summary>
/// Sesiunea: cookie-ul de autentificare al ASP.NET Core Identity, pus la intrarea prin contul
/// firmei (<see cref="SsoSignIn"/>). Se închide odată cu browserul, după <see cref="IdleTimeout"/>
/// fără cereri (expirarea se mută mai departe când a trecut jumătate din ea, sliding expiration)
/// și oricum după <see cref="MaxAge"/> de la intrare, oricâte cereri ar fi.
/// </summary>
public static class SessionCookie
{
    public const string Name = "Logistics.Auth";

    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(2);

    /// <summary>
    /// Cât ține cel mult o sesiune (o tură): apoi omul trece din nou pe la furnizor, deci cine a
    /// fost scos de acolo (sau a pierdut rolul) iese cel târziu atunci.
    /// </summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(12);

    // când s-a intrat (în cookie, păstrat și când expirarea se mută mai departe)
    private const string SignedInAt = "logistics.signed-in-at";

    public static void Configure(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = Name;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/login";
        options.LogoutPath = "/logout";
        options.ExpireTimeSpan = IdleTimeout;
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = ValidateAsync;
        // autentificat, dar fără voie: 403 și pagina de eroare, nu o redirecționare
        // (pentru API, ASP.NET Core răspunde singur cu 401 sau 403, fără redirecționări)
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;

            return Task.CompletedTask;
        };
    }

    /// <summary>
    /// Cookie-ul la intrare: al browserului deschis, cel mult <see cref="MaxAge"/>, cu ID token-ul
    /// de la furnizor (pentru ieșire, <c>id_token_hint</c>).
    /// </summary>
    public static AuthenticationProperties Properties(DateTimeOffset now, string? idToken)
    {
        var properties = new AuthenticationProperties(new Dictionary<string, string?>
        {
            [SignedInAt] = now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
        })
        {
            IsPersistent = false,
        };
        if (idToken is not null)
        {
            properties.StoreTokens([new AuthenticationToken { Name = "id_token", Value = idToken }]);
        }

        return properties;
    }

    /// <summary>
    /// La fiecare cerere: utilizatorul se citește din bază și amprenta lui de securitate trebuie
    /// să fie cea din cookie (<see cref="SignInManager{TUser}.ValidateSecurityStampAsync(System.Security.Claims.ClaimsPrincipal)"/>).
    /// Ștergerea contului din bază închide sesiunea, iar schimbarea rolului în bază se vede la
    /// următoarea cerere. Sesiunea se închide după <see cref="MaxAge"/> de la intrare.
    /// </summary>
    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var signIn = context.HttpContext.RequestServices.GetRequiredService<SignInManager<User>>();
        var user = Expired(context) ? null : await signIn.ValidateSecurityStampAsync(context.Principal).ConfigureAwait(false);
        if (user is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme).ConfigureAwait(false);

            return;
        }

        context.ReplacePrincipal(await signIn.CreateUserPrincipalAsync(user).ConfigureAwait(false));
        CurrentUser.Set(context.HttpContext, user);
    }

    // fără ora intrării (un cookie pus altfel decât prin Properties): închisă
    private static bool Expired(CookieValidatePrincipalContext context) =>
        !context.Properties.Items.TryGetValue(SignedInAt, out var value)
        || !long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
        || context.Options.TimeProvider!.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(seconds) >= MaxAge;
}
