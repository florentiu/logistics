using Logistics.Domain.Settings;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Shell;

/// <summary><c>GET /api/app</c>: instalarea, pentru fereastra aplicației React: numele firmei (din Setări) și versiunea.</summary>
[ApiController]
[Produces("application/json")]
public sealed class AppApiController(SettingsStore settings, IConfiguration configuration) : ControllerBase
{
    /// <summary>Versiunea din bara de status; la o instalare, <c>Logistics__Version</c>.</summary>
    public const string VersionSetting = "Logistics:Version";

    public const string DefaultVersion = "0.1";

    [HttpGet("api/app")]
    [ProducesResponseType<AppResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<AppResponse> GetAsync(CancellationToken cancellationToken) =>
        new((await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Company.Name,
            configuration[VersionSetting] is { Length: > 0 } version ? version : DefaultVersion);
}

/// <summary>Instalarea: numele firmei (gol până se completează în Setări) și versiunea.</summary>
public sealed record AppResponse(string Company, string Version);
