using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Geo;
using Tms.Planning;
using Tms.Settings;
using Tms.Shared;
using Tms.Transport;
using Tms.Web.Infrastructure;
using Tms.Web.Modules.Platform;

namespace Tms.Web.Http.Controllers.Api;

/// <summary>
/// <code>
/// GET    /api/settings        setările planificării + opțiunile pentru formular
/// PUT    /api/settings        salvează (422 cu erori pe câmp dacă ceva nu e valid)
/// DELETE /api/settings        revine la valorile implicite
/// POST   /api/settings/logo   PNG, JPG sau WebP, cel mult 2 MB (câmpul „logo”)
/// DELETE /api/settings/logo
/// </code>
/// Schimbările sunt doar ale administratorului. Salvarea trece prin planificare: planul de azi
/// devine din nou neconfirmat.
/// </summary>
[Route("api/settings")]
public sealed class SettingsController(PlanService planning, ISecrets secrets, SettingsStore settings, LogoFiles files) : Controller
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
    public async Task<IActionResult> UpdateAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? input, CancellationToken cancellationToken)
    {
        var body = input as JsonObject ?? [];
        var form = SettingsForm.Submit(body, await planning.SettingsAsync(cancellationToken));
        var errors = new OrderedDictionary<string, string>(form.Errors);

        // cheile API vin în același formular, dar se păstrează criptate, separat (rândul i → transportatorul i)
        var keys = (body["carriers"] as JsonArray ?? []).Select(row => row is JsonObject carrier ? Texts.Trim(Text(carrier["apiKey"])) : "").ToList();
        string Key(int i) => i < keys.Count ? keys[i] : "";
        if (errors.Count == 0)
        {
            var carriers = form.Settings().Rules.Carriers.All;
            for (var i = 0; i < carriers.Count; i++)
            {
                if (carriers[i].Integration == "innoship" && Key(i).Length == 0 && await secrets.GetAsync(carriers[i].SecretKey, cancellationToken) is null)
                {
                    errors[$"carriers.{i}.apiKey"] = "Pune cheia API de la Innoship.";
                }
            }
        }
        if (errors.Count > 0)
        {
            return new JsonResult(new JsonObject
            {
                ["error"] = "Verifică valorile marcate.",
                ["errors"] = new JsonObject(errors.Select(e => KeyValuePair.Create(e.Key, (JsonNode?)e.Value))),
            })
            { StatusCode = StatusCodes.Status422UnprocessableEntity };
        }

        var saved = form.Settings();
        await planning.SaveSettingsAsync(saved, cancellationToken);
        var list = saved.Rules.Carriers.All;
        for (var i = 0; i < list.Count; i++)
        {
            if (Key(i).Length > 0)
            {
                await secrets.SetAsync(list[i].SecretKey, Key(i), cancellationToken);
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

    private static JsonResult Refused(string error) =>
        new(new { error }) { StatusCode = StatusCodes.Status422UnprocessableEntity };

    // ca (string) din PHP: un text rămâne text, un număr devine textul lui, restul nimic
    private static string Text(JsonNode? value) => value?.GetValueKind() switch
    {
        JsonValueKind.String => value.GetValue<string>(),
        JsonValueKind.Number => value.ToJsonString(),
        _ => "",
    };
}
