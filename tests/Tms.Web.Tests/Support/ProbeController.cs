using Microsoft.AspNetCore.Mvc;
using Tms.Web.Accounts;

namespace Tms.Web.Tests.Support;

/// <summary>
/// O pagină doar pentru teste, care cere autentificare ca toate paginile aplicației: spune cine
/// e autentificat și cu ce rol (<see cref="CurrentUser"/>, citit din bază la fiecare cerere).
/// </summary>
[Route("test")]
public sealed class ProbeController(CurrentUser current) : Controller
{
    [HttpGet("whoami")]
    public IActionResult WhoAmI() => Content(current.User is { } user ? $"{user.Email} {user.Role}" : "nimeni");
}
