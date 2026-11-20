using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Tms.Web.Accounts;

/// <summary>
/// Ce ține cookie-ul de autentificare despre utilizator: id-ul, numele, emailul și rolul. Se
/// refac din bază la fiecare cerere (<see cref="SessionCookie"/>), deci un rol schimbat sau
/// un cont șters se văd imediat, ca în Laravel.
/// </summary>
public sealed class UserClaims : IUserClaimsPrincipalFactory<User>
{
    /// <summary>Tokenul „Ține-mă minte” de la intrare; doar în cookie-urile „ținute minte”.</summary>
    public const string RememberToken = "tms:remember";

    public Task<ClaimsPrincipal> CreateAsync(User user) => Task.FromResult(Principal(user));

    public static ClaimsPrincipal Principal(User user, string? rememberToken = null)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
        ];
        if (rememberToken is not null)
        {
            claims.Add(new Claim(RememberToken, rememberToken));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme, ClaimTypes.Name, ClaimTypes.Role));
    }
}
