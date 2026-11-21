using System.Text.Json.Nodes;
using Logistics.Geo;
using Logistics.Planning;
using Logistics.Settings;
using Logistics.Shared;
using Logistics.Transport;
using Logistics.Web.Infrastructure;
using Logistics.Web.Modules.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Http.Controllers.Api;

/// <summary>
/// <code>
/// GET    /api/settings        setările planificării + opțiunile pentru formular
/// PUT    /api/settings        salvează (422, ProblemDetails cu erori pe câmp, dacă ceva nu e valid)
/// DELETE /api/settings        revine la valorile implicite
/// POST   /api/settings/logo   PNG, JPG sau WebP, cel mult 2 MB (câmpul „logo”)
/// DELETE /api/settings/logo
/// </code>
/// Schimbările sunt doar ale administratorului. Salvarea trece prin planificare: planul de azi
/// devine din nou neconfirmat.
/// </summary>
[Route("api/settings")]
[ApiController]
public sealed class SettingsController(PlanService planning, ISecrets secrets, SettingsStore settings, LogoFiles files, SettingsValidator validator) : Controller
{
    private const int MaxLogoBytes = 2 * 1024 * 1024;
    private const int MaxLogoSide = 4000;

    [HttpGet]
    public async Task<IActionResult> ShowAsync(CancellationToken cancellationToken)
    {
        var current = await planning.SettingsAsync(cancellationToken);
        var apiKeys = new JsonObject();
        foreach (var carrier in current.Rules.Carriers.All)
        {
            apiKeys[carrier.Id] = await secrets.GetAsync(carrier.SecretKey, cancellationToken) is not null; // doar dacă există, niciodată cheia
        }

        return Json(new JsonObject
        {
            ["settings"] = current.ToJson(),
            ["cities"] = new JsonArray([.. Locations.CityNames().Select(c => (JsonNode?)c)]),
            ["zones"] = new JsonObject(Locations.Zones.Select(z => KeyValuePair.Create(z.Key, (JsonNode?)z.Value))),
            ["fleet"] = new JsonArray([.. (await planning.FleetAsync(cancellationToken)).Select(v => (JsonNode?)v.ToJson())]),
            ["carrier"] = new JsonObject
            {
                ["integrations"] = new JsonObject(Carrier.Integrations.Select(i => KeyValuePair.Create(i.Key, (JsonNode?)i.Value))),
                ["colors"] = Carrier.Colors,
                ["apiKeys"] = apiKeys,
            },
        });
    }

    [HttpPut]
    [Authorize(PlatformModule.ChangeSettings)]
    public async Task<IActionResult> UpdateAsync([FromBody] SettingsDocument sent, CancellationToken cancellationToken)
    {
        var (prepared, apiKeys) = SettingsSubmission.Prepare(sent, await planning.SettingsAsync(cancellationToken));
        var errors = new OrderedDictionary<string, string>(ApiProblems.Errors(await validator.ValidateAsync(prepared, cancellationToken)));

        // cheile API vin în același formular, dar se păstrează protejate, separat (rândul i → transportatorul i)
        if (errors.Count == 0)
        {
            for (var i = 0; i < prepared.Carriers.Count; i++)
            {
                var carrier = prepared.Carriers[i].ToCarrier();
                if (carrier.Integration == Carrier.InnoshipIntegration && apiKeys[i].Length == 0 && await secrets.GetAsync(carrier.SecretKey, cancellationToken) is null)
                {
                    errors[$"carriers[{i}].apiKey"] = "Pune cheia API de la Innoship.";
                }
            }
        }
        if (errors.Count > 0)
        {
            return this.FieldErrors("Verifică valorile marcate.", errors);
        }

        var saved = CompanySettings.From(prepared);
        await planning.SaveSettingsAsync(saved, cancellationToken);
        var list = saved.Rules.Carriers.All;
        for (var i = 0; i < list.Count; i++)
        {
            if (apiKeys[i].Length > 0)
            {
                await secrets.SetAsync(list[i].SecretKey, apiKeys[i], cancellationToken);
            }
        }

        return await ShowAsync(cancellationToken);
    }

    [HttpDelete]
    [Authorize(PlatformModule.ChangeSettings)]
    public async Task<IActionResult> ResetAsync(CancellationToken cancellationToken)
    {
        await planning.ResetSettingsAsync(cancellationToken);

        return await ShowAsync(cancellationToken);
    }

    [HttpPost("logo")]
    [Authorize(PlatformModule.ChangeSettings)]
    [RequestSizeLimit(MaxLogoBytes + 64 * 1024)]
    public async Task<IActionResult> UploadLogoAsync(IFormFile? logo, CancellationToken cancellationToken)
    {
        if (logo is null || logo.Length == 0)
        {
            return Refused("Alege o imagine.");
        }
        if (logo.Length > MaxLogoBytes)
        {
            return Refused("Imaginea e prea mare (cel mult 2 MB).");
        }

        using var content = new MemoryStream();
        await logo.CopyToAsync(content, cancellationToken);
        if (ImageProbe.Read(content.GetBuffer().AsSpan(0, (int)content.Length)) is not { } image)
        {
            return Refused("Logo-ul trebuie să fie PNG, JPG sau WebP.");
        }
        if (image.Width > MaxLogoSide || image.Height > MaxLogoSide)
        {
            return Refused("Imaginea e prea mare (cel mult 4000 × 4000 px).");
        }

        content.Position = 0;
        await settings.SetLogoAsync(await files.StoreAsync(content, image.Extension, cancellationToken), cancellationToken);

        return await ShowAsync(cancellationToken);
    }

    [HttpDelete("logo")]
    [Authorize(PlatformModule.ChangeSettings)]
    public async Task<IActionResult> DeleteLogoAsync(CancellationToken cancellationToken)
    {
        files.Delete();
        await settings.SetLogoAsync("", cancellationToken);

        return await ShowAsync(cancellationToken);
    }

    private ObjectResult Refused(string error) => Problem(detail: error, statusCode: StatusCodes.Status422UnprocessableEntity);
}
