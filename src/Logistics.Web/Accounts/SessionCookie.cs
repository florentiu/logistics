using System.Globalization;
using System.Security.Claims;
using Logistics.Infrastructure.Accounts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Logistics.Web.Accounts;

/// <summary>
/// Sesiunea: cookie-ul de autentificare al API-ului, pus la intrarea prin contul firmei
/// (<see cref="SsoSignIn"/>). Pleacă doar spre API, de pe pagini ale aceluiași site (<c>SameSite=Strict</c>:
/// aplicația React, <see cref="Frontend"/>), iar JavaScript-ul nu-l poate citi. Se închide odată cu
/// browserul, după <see cref="IdleTimeout"/> fără cereri (expirarea se mută mai departe când a trecut
/// jumătate din ea, sliding expiration) și oricum după <see cref="MaxAge"/> de la intrare, oricâte
/// cereri ar fi. Fără sesiune, răspunsul e 401; fără drept, 403: API-ul nu are pagini spre care să
/// trimită, la login duce aplicația.
/// </summary>
public static class SessionCookie
{
    public const string Name = "Logistics.Auth";

    internal const string Scheme = "Identity.Application";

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
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LogoutPath = "/logout";
        options.ExpireTimeSpan = IdleTimeout;
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = ValidateAsync;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;

            return Task.CompletedTask;
        };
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
    /// La fiecare cerere, aplicația citește utilizatorul din bază și compară amprenta lui
    /// de securitate și rolul cu cele din cookie. Ștergerea contului sau o diferență închide
    /// sesiunea. Sesiunea se închide și după <see cref="MaxAge"/> de la intrare.
    /// </summary>
    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        User? user = null;
        if (!Expired(context)
            && int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            var accounts = context.HttpContext.RequestServices.GetRequiredService<UserAccounts>();
            user = await accounts.FindAsync(id, context.HttpContext.RequestAborted).ConfigureAwait(false);
        }

        if (user is null
            || !string.Equals(user.SecurityStamp, principal?.FindFirstValue(UserClaims.SecurityStamp), StringComparison.Ordinal)
            || !string.Equals(user.Role, principal?.FindFirstValue(ClaimTypes.Role), StringComparison.Ordinal))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(Scheme).ConfigureAwait(false);

            return;
        }

        context.ReplacePrincipal(UserClaims.Create(user));
        CurrentUser.Set(context.HttpContext, user);
    }

    // fără ora intrării (un cookie pus altfel decât prin Properties): închisă
    private static bool Expired(CookieValidatePrincipalContext context) =>
        !context.Properties.Items.TryGetValue(SignedInAt, out var value)
        || !long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
        || context.Options.TimeProvider!.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(seconds) >= MaxAge;
}
