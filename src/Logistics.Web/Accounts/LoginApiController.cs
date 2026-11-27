using Logistics.Domain.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Accounts;

/// <summary>
/// <c>GET /api/login?error=</c>: ce arată pagina de login a aplicației React, și fără cont: numele
/// firmei, ce n-a mers la intrarea de dinainte (<see cref="LoginController.SsoErrors"/>) și dacă omul e
/// deja în cont (atunci pagina îl duce mai departe). Butonul paginii duce la <c>/login/sso</c>
/// (<see cref="LoginController"/>).
/// </summary>
[ApiController]
[AllowAnonymous]
[Produces("application/json")]
public sealed class LoginApiController(SettingsStore settings) : ControllerBase
{
    [HttpGet("api/login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    public async Task<LoginResponse> GetAsync(string? error, CancellationToken cancellationToken)
    {
        var company = (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Company.Name;
        var message = error is not null && LoginController.SsoErrors.TryGetValue(error, out var text) ? text : null;

        return new LoginResponse(company, message, User.Identity?.IsAuthenticated == true);
    }
}

/// <summary>Pagina de login: firma, eroarea intrării de dinainte (sau null) și dacă omul e deja în cont.</summary>
public sealed record LoginResponse(string Company, string? Error, bool SignedIn);
