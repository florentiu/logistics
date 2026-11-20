using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Web.Appearance;
using Tms.Web.Modules.Platform;

namespace Tms.Web.Http.Controllers.Api;

/// <summary>
/// <code>
/// GET    /api/appearance          aspectul salvat + variantele pentru formular
/// POST   /api/appearance/preview  tokenurile pentru alegerile trimise (fără să le salveze)
/// PUT    /api/appearance          salvează (doar administratorul)
/// DELETE /api/appearance          revine la aspectul implicit (doar administratorul)
/// </code>
/// </summary>
[Route("api/appearance")]
public sealed class AppearanceController(CompanyAppearance appearance) : Controller
{
    private const string Invalid = "Verifică valorile marcate.";

    [HttpGet]
    public async Task<IActionResult> ShowAsync(CancellationToken cancellationToken)
    {
        var settings = await appearance.SettingsAsync(cancellationToken);

        return Json(new JsonObject
        {
            ["appearance"] = settings.ToJson(),
            ["tokens"] = Tokens(settings),
            ["themes"] = new JsonArray([
                .. Themes.Presets.Select(t => (JsonNode?)new JsonObject
                {
                    ["id"] = t.Key,
                    ["title"] = t.Value.Title,
                    ["note"] = t.Value.Note,
                    ["scheme"] = t.Value.Scheme,
                    ["swatch"] = new JsonArray([.. Swatch.Select(token => (JsonNode?)t.Value.Tokens[token])]),
                }),
            ]),
            ["radii"] = Titles(Themes.Radii.Select(r => KeyValuePair.Create(r.Key, r.Value.Title))),
            ["fonts"] = Titles(Themes.Fonts.Select(f => KeyValuePair.Create(f.Key, f.Value.Title))),
            ["shells"] = Titles(Themes.Shells),
        });
    }

    [HttpPost("preview")]
    public IActionResult Preview([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? input)
    {
        var (settings, errors) = CompanyAppearance.Clean(input as JsonObject ?? []);

        return errors.Count > 0
            ? Invalid422(errors)
            : Json(new JsonObject { ["tokens"] = Tokens(settings), ["scheme"] = Themes.Presets[settings.Theme].Scheme });
    }

    [HttpPut]
    [Authorize(PlatformModule.ChangeSettings)]
    public async Task<IActionResult> UpdateAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] JsonNode? input, CancellationToken cancellationToken)
    {
        var (settings, errors) = CompanyAppearance.Clean(input as JsonObject ?? []);
        if (errors.Count > 0)
        {
            return Invalid422(errors);
        }
        await appearance.SaveAsync(settings, cancellationToken);

        return await ShowAsync(cancellationToken);
    }

    [HttpDelete]
    [Authorize(PlatformModule.ChangeSettings)]
    public async Task<IActionResult> ResetAsync(CancellationToken cancellationToken)
    {
        await appearance.ResetAsync(cancellationToken);

        return await ShowAsync(cancellationToken);
    }

    // culorile din mostra fiecărei teme, în pagina Aspect
    private static readonly string[] Swatch = ["bg", "surface", "ink", "accent", "flota", "carrier-1", "carrier-2", "neplanificat"];

    private static JsonObject Tokens(AppearanceChoice settings) =>
        Titles(CompanyAppearance.Tokens(settings));

    private static JsonObject Titles(IEnumerable<KeyValuePair<string, string>> values) =>
        new(values.Select(v => KeyValuePair.Create(v.Key, (JsonNode?)v.Value)));

    private static JsonResult Invalid422(IReadOnlyDictionary<string, string> errors) =>
        new(new JsonObject { ["error"] = Invalid, ["errors"] = Titles(errors) }) { StatusCode = StatusCodes.Status422UnprocessableEntity };
}
