using Logistics.Web.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Adrese doar pentru teste, care cer autentificare ca tot API-ul: cine e
/// autentificat și cu ce rol (<see cref="CurrentUser"/>, citit din bază la fiecare cerere), una
/// care se strică (500) și una doar pentru administrator (403).
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)] // nu e în contractul API-ului (openapi.json)
[Route("test")]
public sealed class ProbeController(CurrentUser current) : ControllerBase
{
    [HttpGet("whoami")]
    public IActionResult WhoAmI() => Content(current.User is { } user ? $"{user.Email} {user.Role}" : "nimeni");

    [HttpGet("broken")]
    [HttpGet("/api/test/broken")]
    public IActionResult Broken() => throw new InvalidOperationException($"Pagina de test s-a stricat ({Request.Path}).");

    [HttpGet("admin")]
    [Authorize(Permissions.ChangeSettings)]
    public IActionResult AdminOnly() => Content("doar administratorul");
}
