using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Logistics.Web.Accounts;

/// <summary>
/// Ce ține cookie-ul de autentificare despre utilizator: id-ul, numele, emailul, rolul și
/// amprenta de securitate. Se refac din bază la fiecare cerere (<see cref="SessionCookie"/>),
/// deci un rol schimbat sau un cont șters se văd imediat.
/// </summary>
public sealed class UserClaims(IOptions<IdentityOptions> options) : IUserClaimsPrincipalFactory<User>
{
    public Task<ClaimsPrincipal> CreateAsync(User user)
    {
        var types = options.Value.ClaimsIdentity;
        var identity = new ClaimsIdentity(
            [
                new Claim(types.UserIdClaimType, user.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(types.EmailClaimType, user.Email),
                new Claim(types.RoleClaimType, user.Role),
                new Claim(types.SecurityStampClaimType, user.SecurityStamp),
            ],
            IdentityConstants.ApplicationScheme,
            ClaimTypes.Name,
            types.RoleClaimType);

        return Task.FromResult(new ClaimsPrincipal(identity));
    }
}
