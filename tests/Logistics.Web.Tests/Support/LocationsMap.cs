using System.Text.Json.Nodes;

namespace Logistics.Web.Tests.Support;

/// <summary>Harta locațiilor (<c>GET /api/warehouse/locations</c>), cum o citesc testele: o locație după cod.</summary>
internal static class LocationsMap
{
    /// <summary>Locația cu codul dat, din rândurile hărții.</summary>
    public static JsonNode Cell(JsonNode map, string code) =>
        map["rows"]!.AsArray()
            .SelectMany(row => row!["levels"]!.AsArray())
            .SelectMany(level => level!["cells"]!.AsArray())
            .Single(cell => cell?["code"]?.GetValue<string>() == code)!;

    /// <summary>Locația cu codul dat, de pe harta de acum.</summary>
    public static async Task<JsonNode> CellAsync(TestBrowser browser, string code) =>
        Cell(await browser.GetJsonAsync("/api/warehouse/locations"), code);

    /// <summary>Starea locației, culoarea ei și motivul blocării.</summary>
    public static (string State, string Tone, string? Blocked) State(JsonNode cell) =>
        (cell["state"]!.GetValue<string>(), cell["tone"]!.GetValue<string>(), cell["blocked"]?.GetValue<string>());
}
