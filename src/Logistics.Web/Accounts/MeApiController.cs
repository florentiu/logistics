using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Accounts;

/// <summary>
/// <c>GET /api/me</c>: cine e în cont, pentru aplicația React: numele (fără nume, emailul), emailul,
/// rolul și permisiunile lui, după aceleași politici ca rutele (<see cref="Permissions"/>). Fără cont,
/// 401, ca tot API-ul.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class MeApiController(CurrentUser current, IAuthorizationService authorization) : ControllerBase
{
    [HttpGet("api/me")]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MeResponse>> GetAsync()
    {
        if (current.User is not { } user)
        {
            return Unauthorized();
        }

        List<string> allowed = [];
        foreach (var permission in Permissions.All)
        {
            if ((await authorization.AuthorizeAsync(User, permission).ConfigureAwait(false)).Succeeded)
            {
                allowed.Add(permission);
            }
        }

        return new MeResponse(user.DisplayName, user.Email, user.Role, allowed);
    }
}

/// <summary>Omul din cont: numele, emailul, rolul (<c>admin</c>, <c>dispecer</c>) și permisiunile lui.</summary>
public sealed record MeResponse(string Name, string Email, string Role, IReadOnlyList<string> Permissions);
