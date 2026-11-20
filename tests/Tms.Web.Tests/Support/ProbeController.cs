using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tms.Web.Accounts;
using Tms.Web.Modules.Platform;

namespace Tms.Web.Tests.Support;

/// <summary>
/// Pagini doar pentru teste, care cer autentificare ca toate paginile aplicației: cine e
/// autentificat și cu ce rol (<see cref="CurrentUser"/>, citit din bază la fiecare cerere), una
/// care se strică (pagina „Ceva n-a mers”), una doar pentru administrator (pagina 403) și una
/// sub Comenzi, cu fereastra aplicației (secțiunea Transport, până vin paginile ei).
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
    [Authorize(PlatformModule.ChangeSettings)]
    public IActionResult AdminOnly() => Content("doar administratorul");

    [HttpGet("/orders/test")]
    public IActionResult InTransport()
    {
        ViewData["Title"] = "Probă";

        return View("~/Views/Settings/Index.cshtml", false);
    }
}
