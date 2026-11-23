using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Kernel;
using Logistics.Kernel.Geo;
using Logistics.Planning.Domain;
using Logistics.Planning.Http;
using Logistics.Platform.Http;
using Logistics.Platform.Modules;
using Logistics.Settings.Domain;
using Logistics.Settings.Domain.Transport;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Host.Http.Controllers.Api;

/// <summary>
/// <code>
/// GET    /api/settings        setările planificării + opțiunile pentru formular
/// PUT    /api/settings        salvează (422, ProblemDetails cu erori pe câmp, dacă ceva nu e valid)
/// DELETE /api/settings        revine la valorile implicite
/// </code>
/// Schimbările sunt doar ale administratorului. Salvarea trece prin planificare: planul de azi
/// devine din nou neconfirmat.
/// </summary>
[Route("api/settings")]
[ApiController]
public sealed class SettingsController(PlanService planning, ISecrets secrets, SettingsValidator validator) : Controller
{
    [HttpGet]
    public async Task<IActionResult> ShowAsync(CancellationToken cancellationToken)
    {
        var current = await planning.SettingsAsync(cancellationToken);
        var apiKeys = new JsonObject();
        foreach (var carrier in current.Rules.Carriers.All)
        {
            apiKeys[carrier.Id] = await secrets.GetAsync(carrier.SecretKey, cancellationToken) is not null; // doar dacă există, niciodată cheia
        }
        var fleet = await planning.FleetAsync(cancellationToken);

        return Json(new JsonObject
        {
            ["settings"] = current.ToJson(),
            ["cities"] = new JsonArray([.. Locations.CityNames().Select(c => (JsonNode?)c)]),
            ["zones"] = new JsonObject(Locations.Zones.Select(z => KeyValuePair.Create(z.Key, (JsonNode?)z.Value))),
            ["fleet"] = JsonSerializer.SerializeToNode(fleet.Select(VehicleResponse.From), JsonSerializerOptions.Web),
            ["carrier"] = new JsonObject
            {
                ["integrations"] = new JsonObject(Carrier.Integrations.Select(i => KeyValuePair.Create(i.Key, (JsonNode?)i.Value))),
                ["colors"] = Carrier.Colors,
                ["apiKeys"] = apiKeys,
            },
        });
    }

    [HttpPut]
    [Authorize(PlatformPermissions.ChangeSettings)]
    public async Task<IActionResult> UpdateAsync([FromBody] SettingsDocument sent, CancellationToken cancellationToken)
    {
        var (prepared, apiKeys) = SettingsSubmission.Prepare(sent);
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
    [Authorize(PlatformPermissions.ChangeSettings)]
    public async Task<IActionResult> ResetAsync(CancellationToken cancellationToken)
    {
        await planning.ResetSettingsAsync(cancellationToken);

        return await ShowAsync(cancellationToken);
    }
}
