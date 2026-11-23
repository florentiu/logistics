using Logistics.Host.Accounts;
using Logistics.Platform.Modules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Host.Tests.Support;

/// <summary>
/// Pagini doar pentru teste, care cer autentificare ca toate paginile aplicației: cine e
/// autentificat și cu ce rol (<see cref="CurrentUser"/>, citit din bază la fiecare cerere), una
/// care se strică (pagina „Ceva n-a mers”) și una doar pentru administrator (pagina 403).
/// </summary>
[Route("test")]
public sealed class ProbeController(CurrentUser current) : Controller
{
    [HttpGet("whoami")]
    public IActionResult WhoAmI() => Content(current.User is { } user ? $"{user.Email} {user.Role}" : "nimeni");

    [HttpGet("broken")]
    [HttpGet("/api/test/broken")]
    public IActionResult Broken() => throw new InvalidOperationException($"Pagina de test s-a stricat ({Request.Path}).");

    [HttpGet("admin")]
    [Authorize(PlatformPermissions.ChangeSettings)]
    public IActionResult AdminOnly() => Content("doar administratorul");
}
