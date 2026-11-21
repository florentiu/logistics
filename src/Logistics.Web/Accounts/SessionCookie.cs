using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace Logistics.Web.Accounts;

/// <summary>
/// Sesiunea: cookie-ul de autentificare al ASP.NET Core Identity. Expiră după
/// <see cref="IdleTimeout"/> fără cereri și se închide odată cu browserul; cu „Ține-mă minte”
/// rămâne și după închiderea browserului și expiră după <see cref="RememberFor"/> fără cereri.
/// Expirarea se mută mai departe când a trecut jumătate din ea (sliding expiration). Intrarea
/// prin contul firmei ține cel mult <see cref="SsoMaxAge"/>, oricâte cereri ar fi.
/// </summary>
public static class SessionCookie
{
    public const string Name = "Logistics.Auth";

    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(2);

    public static readonly TimeSpan RememberFor = TimeSpan.FromDays(14);

    /// <summary>
    /// Cât ține cel mult o sesiune deschisă prin contul firmei (o tură): apoi omul trece din nou
    /// pe la furnizor, deci cine a fost scos de acolo (sau a pierdut rolul) iese cel târziu atunci.
    /// </summary>
    public static readonly TimeSpan SsoMaxAge = TimeSpan.FromHours(12);

    // când s-a intrat prin contul firmei (în cookie, păstrat și când expirarea se mută mai departe)
    private const string SsoSignedInAt = "logistics.sso.signed-in-at";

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

    /// <summary>Cookie-ul la intrare: al browserului deschis, sau ținut minte <see cref="RememberFor"/>.</summary>
    public static AuthenticationProperties Properties(bool remember, DateTimeOffset now) => remember
        ? new AuthenticationProperties { IsPersistent = true, IssuedUtc = now, ExpiresUtc = now + RememberFor }
        : new AuthenticationProperties { IsPersistent = false };

    /// <summary>
    /// Cookie-ul la intrarea prin contul firmei: al browserului deschis, cel mult <see cref="SsoMaxAge"/>,
    /// cu ID token-ul de la furnizor (pentru ieșire, <c>id_token_hint</c>).
    /// </summary>
    public static AuthenticationProperties SsoProperties(DateTimeOffset now, string? idToken)
    {
        var properties = new AuthenticationProperties(new Dictionary<string, string?>
        {
            [SsoSignedInAt] = now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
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
    /// Un cont șters sau cu parola schimbată iese din aplicație; un rol schimbat se vede imediat.
    /// O sesiune deschisă prin contul firmei se închide după <see cref="SsoMaxAge"/>.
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

    private static bool Expired(CookieValidatePrincipalContext context) =>
        context.Properties.Items.TryGetValue(SsoSignedInAt, out var value)
        && long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
        && context.Options.TimeProvider!.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(seconds) >= SsoMaxAge;
}
