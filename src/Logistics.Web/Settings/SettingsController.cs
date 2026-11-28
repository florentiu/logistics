using Logistics.Domain.Geo;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Rotation;
using Logistics.Web.Accounts;
using Logistics.Web.Http;
using Logistics.Web.Planning;
using Logistics.Web.Warehouse;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Settings;

/// <summary>
/// <code>
/// GET    /api/settings        setările planificării + opțiunile pentru formular
/// PUT    /api/settings        salvează (422, ProblemDetails cu erori pe câmp, dacă ceva nu e valid)
/// DELETE /api/settings        revine la valorile implicite
/// </code>
/// Le vede oricine e în cont; le schimbă doar administratorul. Salvarea trece prin planificare: planul
/// de azi devine din nou neconfirmat.
/// </summary>
[Route("api/settings")]
[ApiController]
public sealed class SettingsController(PlanService planning, ISecrets secrets, SettingsValidator validator, IAuthorizationService authorization) : Controller
{
    [HttpGet]
    public async Task<SettingsResponse> ShowAsync(CancellationToken cancellationToken)
    {
        var current = await planning.SettingsAsync(cancellationToken);
        var apiKeys = new Dictionary<string, bool>();
        foreach (var carrier in current.Rules.Carriers.All)
        {
            apiKeys[carrier.Id] = await secrets.GetAsync(carrier.SecretKey, cancellationToken) is not null; // doar dacă există, niciodată cheia
        }
        var fleet = await planning.FleetAsync(cancellationToken);
        var canEdit = (await authorization.AuthorizeAsync(User, Permissions.ChangeSettings)).Succeeded;

        return new SettingsResponse(
            current.ToDocument(),
            Locations.CityNames(),
            Locations.Zones,
            [.. StockRotation.All.Select(RotationOption.Of)],
            [.. fleet.Select(VehicleResponse.From)],
            new CarrierChoices(Carrier.Integrations, Carrier.Colors, apiKeys),
            canEdit);
    }

    [HttpPut]
    [Authorize(Permissions.ChangeSettings)]
    [ProducesResponseType<SettingsResponse>(StatusCodes.Status200OK)]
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

        return Json(await ShowAsync(cancellationToken));
    }

    [HttpDelete]
    [Authorize(Permissions.ChangeSettings)]
    public async Task<SettingsResponse> ResetAsync(CancellationToken cancellationToken)
    {
        await planning.ResetSettingsAsync(cancellationToken);

        return await ShowAsync(cancellationToken);
    }
}

/// <summary>
/// Setările și ce îi trebuie formularului: localitățile (depozitul), zonele (cine duce comenzile mici),
/// regulile de rotație, vehiculele flotei și alegerile pentru transportatori. <c>CanEdit</c>: cine cere
/// le poate schimba (administratorul); ceilalți le văd doar.
/// </summary>
public sealed record SettingsResponse(
    SettingsDocument Settings,
    IReadOnlyList<string> Cities,
    IReadOnlyDictionary<string, string> Zones,
    IReadOnlyList<RotationOption> Rotations,
    IReadOnlyList<VehicleResponse> Fleet,
    CarrierChoices Carrier,
    bool CanEdit);

/// <summary>
/// Alegerile pentru un transportator: integrările (cheie → nume), câte culori are tema și, pe
/// transportator, dacă are o cheie API salvată (niciodată cheia).
/// </summary>
public sealed record CarrierChoices(IReadOnlyDictionary<string, string> Integrations, int Colors, IReadOnlyDictionary<string, bool> ApiKeys);
