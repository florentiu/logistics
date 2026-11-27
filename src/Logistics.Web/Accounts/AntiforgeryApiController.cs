using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Accounts;

/// <summary>
/// <c>GET /api/antiforgery</c>: tokenul antiforgery al omului din cont, pentru cererile aplicației
/// React care schimbă ceva: în antetul <c>headerName</c> (API-ul) sau în câmpul <c>formFieldName</c>
/// al unui formular (ieșirea). Cookie-ul pereche îl pune tot răspunsul ăsta.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class AntiforgeryApiController(IAntiforgery antiforgery) : ControllerBase
{
    [HttpGet("api/antiforgery")]
    [ProducesResponseType<AntiforgeryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public AntiforgeryResponse Get()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);

        return new AntiforgeryResponse(tokens.RequestToken!, tokens.HeaderName!, tokens.FormFieldName);
    }
}

/// <summary>Tokenul cererii și unde se pune: antetul sau câmpul de formular.</summary>
public sealed record AntiforgeryResponse(string Token, string HeaderName, string FormFieldName);
