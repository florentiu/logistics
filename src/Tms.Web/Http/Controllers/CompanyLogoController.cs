using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tms.Settings;
using Tms.Web.Infrastructure;

namespace Tms.Web.Http.Controllers;

/// <summary><c>GET /company-logo</c>: logo-ul încărcat din Setări (bara de sus, pagina de login, dubele).</summary>
/// <remarks>
/// Se vede și fără cont, ca să apară pe pagina de login (în Laravel cerea cont, deci pe login
/// imaginea nu se încărca). E doar sigla firmei; încărcarea și ștergerea rămân ale administratorului.
/// </remarks>
[AllowAnonymous]
public sealed class CompanyLogoController(SettingsStore settings, LogoFiles files) : Controller
{
    private static readonly Dictionary<string, string> Types = new()
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".webp"] = "image/webp",
    };

    [HttpGet("company-logo")]
    public async Task<IActionResult> ShowAsync(CancellationToken cancellationToken)
    {
        var file = (await settings.LoadAsync(cancellationToken)).Company.LogoFile;
        if (files.PathOf(file) is not { } path || !Types.TryGetValue(Path.GetExtension(file), out var type))
        {
            return NotFound("Nu e încărcat niciun logo.");
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "public, max-age=31536000"; // adresa are ?v=versiune

        return PhysicalFile(path, type);
    }
}
