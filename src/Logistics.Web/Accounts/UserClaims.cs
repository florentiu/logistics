using System.Globalization;
using System.Security.Claims;
using Logistics.Infrastructure.Accounts;

namespace Logistics.Web.Accounts;

/// <summary>
/// Ce ține cookie-ul de autentificare despre utilizator: id-ul, numele, emailul, rolul și
/// amprenta de securitate. Se refac din bază la fiecare cerere (<see cref="SessionCookie"/>),
/// deci un rol schimbat sau un cont șters se văd imediat.
/// </summary>
internal static class UserClaims
{
    internal const string SecurityStamp = "AspNet.Identity.SecurityStamp";

    internal static ClaimsPrincipal Create(User user)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim(SecurityStamp, user.SecurityStamp),
            ],
            SessionCookie.Scheme,
            ClaimTypes.Name,
            ClaimTypes.Role);

        return new ClaimsPrincipal(identity);
    }
}
