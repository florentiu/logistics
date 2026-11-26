using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.Containers;
using Logistics.Domain.Geo;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Http;

namespace Logistics.Infrastructure.Containers.Traqo;

/// <summary>
/// Containerele prin Traqo (traqocontainer.com, API v1, documentat în OpenAPI la
/// <c>/api/v1/openapi.json</c>): <c>GET container/{cod}</c>, cu cheia ca <c>Authorization: Bearer</c>.
/// Traqo găsește singur linia. Un cod nou ia un loc din cota contului; unul deja în cont se
/// reîntreabă gratuit, dar nu mai des decât spune <c>next_refresh_eligible_at</c>.
/// </summary>
/// <remarks>
/// Ce e al lui Traqo rămâne aici: <c>events_table</c> (coduri DCSA în <c>event_code</c>, ora în UTC
/// în <c>timestamp_utc</c>), <c>voyage_plan_table</c> (portul de încărcare și cel de descărcare,
/// <c>leg</c> „pol” și „pod”), <c>vessels_table</c> (IMO-ul navelor) și cele două forme ale
/// erorilor (<c>data.error</c> sau <c>data.code</c>).
/// </remarks>
internal sealed class TraqoSource(IHttpTransport http, ISecrets secrets, TimeProvider clock, Uri? apiUrl = null) : IContainerSource
{
    public const string SourceKey = "traqo";

    public const string UrlSetting = "Logistics:Containers:TraqoUrl";

    public static Uri DefaultUrl { get; } = new("https://traqocontainer.com/api/v1/");

    // adresele relative (container/…) se pun după ultima bară
    private readonly Uri baseUrl = apiUrl is null ? DefaultUrl : new Uri(apiUrl.ToString().TrimEnd('/') + "/");

    public string Key => SourceKey;

    public string Name => "Traqo";

    public async Task<SourceAnswer> TrackAsync(ContainerNumber number, CancellationToken cancellationToken = default)
    {
        if (await secrets.GetAsync(ContainerSettings.SecretName(Key), cancellationToken).ConfigureAwait(false) is not { } key)
        {
            return new SourceAnswer(SourceResult.NoAccess, "Traqo: lipsește cheia API (Containere → Surse).");
        }

        var response = await http.SendAsync(
            "GET",
            new Uri(baseUrl, $"container/{number.Value}"),
            new Dictionary<string, string> { ["Authorization"] = $"Bearer {key}", ["Accept"] = "application/json" },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        var data = response.Json()?["data"];

        return response.Status switch
        {
            200 => Read(data) is { } track
                ? SourceAnswer.Found(track, Utc(data?["next_refresh_eligible_at"]))
                : new SourceAnswer(SourceResult.Unavailable, "Traqo a dat un răspuns pe care aplicația nu-l înțelege."),
            202 => new SourceAnswer(SourceResult.Pending, "Linia nu răspunde acum la Traqo; datele vin mai târziu."),
            401 => new SourceAnswer(SourceResult.NoAccess, "Traqo: cheia API nu e primită. Pune-o din nou în Containere → Surse."),
            402 => new SourceAnswer(SourceResult.LimitReached, Text(data?["error"]) == "payment_overdue"
                ? "Traqo: plata contului e restantă."
                : "Traqo: s-a terminat cota de containere noi a contului."),
            403 => new SourceAnswer(SourceResult.NoAccess, "Traqo: în contul Traqo nu e pornit „Developer mode” (pagina Developer)."),
            404 => Text(data?["discovery"]) == "queued"
                ? new SourceAnswer(SourceResult.Pending, "Traqo îl caută încă la linii; datele vin mai târziu.")
                : new SourceAnswer(SourceResult.NotFound, "Traqo nu-l găsește la nicio linie."),
            429 => new SourceAnswer(SourceResult.Unavailable, "Traqo: prea multe cereri; se întreabă din nou mai târziu.", AskAgainAt: Pause(data)),
            0 => new SourceAnswer(SourceResult.Unavailable, "Traqo nu răspunde."),
            _ => new SourceAnswer(SourceResult.Unavailable, $"Traqo: eroare {response.Status}; se întreabă din nou mai târziu."),
        };
    }

    private static ContainerTrack? Read(JsonNode? data)
    {
        if (data is not JsonObject shipment)
        {
            return null;
        }
        var plan = Rows(shipment["voyage_plan_table"]);
        var tables = new Tables(
            Rows(shipment["vessels_table"])
                .Where(vessel => Text(vessel["vessel_id"]) is not null)
                .GroupBy(vessel => Text(vessel["vessel_id"])!)
                .ToDictionary(group => group.Key, group => Text(group.First()["imo"])),
            // locul porturilor: lat/lng ca numere, latitude/longitude ca text (Traqo le dă pe amândouă)
            Rows(shipment["locations_table"])
                .Select(row => (Code: Text(row["locode"]), At: Location(row["lat"] ?? row["latitude"], row["lng"] ?? row["longitude"])))
                .Where(place => place.Code is not null && place.At is not null)
                .GroupBy(place => place.Code!)
                .ToDictionary(group => group.Key, group => group.First().At!));
        var line = Text(shipment["sealine"]) ?? "";

        return new ContainerTrack(
            new ShippingLine(line, Text(shipment["sealine_name"]) ?? line),
            Leg(plan, "pol", tables),
            Leg(plan, "pod", tables),
            Utc(shipment["eta_utc"]) ?? Local(shipment["eta"], shipment["eta_timezone"] ?? shipment["pod_timezone"]),
            Utc(shipment["ata_utc"]) ?? Local(shipment["ata"], shipment["ata_timezone"] ?? shipment["pod_timezone"]),
            [.. Rows(shipment["events_table"]).Select(row => Event(row, tables)).OfType<ContainerEvent>().OrderBy(e => e.At)]);
    }

    // un eveniment fără oră nu se poate pune pe drum
    private static ContainerEvent? Event(JsonObject row, Tables tables)
    {
        if ((Utc(row["timestamp_utc"]) ?? Local(row["timestamp"] ?? row["date"], row["timezone"])) is not { } at)
        {
            return null;
        }
        var code = Text(row["event_code"]);
        var vessel = Text(row["vessel"]);

        return new ContainerEvent(
            at,
            Kind(code),
            Text(row["is_actual"]) is not ("0" or "false"),
            tables.Place(Text(row["locode"]), Text(row["location"]), Location(row["latitude"], row["longitude"])),
            vessel is null ? null : new Vessel(vessel, Text(row["vessel_id"]) is { } id ? tables.Imo.GetValueOrDefault(id) : null),
            Text(row["voyage"]),
            Text(row["status_description"]) ?? Text(row["description"]) ?? code ?? "");
    }

    private static ContainerEventKind Kind(string? code) => code switch
    {
        "GTIN" => ContainerEventKind.GateIn,
        "LOAD" => ContainerEventKind.Loaded,
        "DEPA" => ContainerEventKind.Departed,
        "ARRI" => ContainerEventKind.Arrived,
        "DISC" => ContainerEventKind.Discharged,
        "GTOT" => ContainerEventKind.GateOut,
        _ => ContainerEventKind.Other,
    };

    private static Port? Leg(IEnumerable<JsonObject> plan, string leg, Tables tables) =>
        plan.FirstOrDefault(row => Text(row["leg"]) == leg) is { } row ? tables.Place(Text(row["locode"]), Text(row["port"]), null) : null;

    // un loc pe hartă doar dacă latitudinea și longitudinea sunt amândouă și pe glob
    private static Point? Location(JsonNode? lat, JsonNode? lng) =>
        Number(lat) is { } latitude and >= -90 and <= 90 && Number(lng) is { } longitude and >= -180 and <= 180 ? new Point(latitude, longitude) : null;

    // 429: până la resetAt, sau după retryAfter secunde, sau (pentru reîntrebările zilei) după retry_after_hours ore
    private DateTimeOffset? Pause(JsonNode? data) =>
        Utc(data?["resetAt"])
        ?? (Number(data?["retryAfter"]) is { } seconds ? clock.GetLocalNow().AddSeconds(seconds) : (DateTimeOffset?)null)
        ?? (Number(data?["retry_after_hours"]) is { } hours ? clock.GetLocalNow().AddHours(hours) : (DateTimeOffset?)null);

    /// <summary>Un moment în UTC („2026-10-23T10:00:00Z”), în ora României.</summary>
    private static DateTimeOffset? Utc(JsonNode? node) =>
        Text(node) is { } text && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment)
            ? RomanianClock.Of(moment)
            : null;

    /// <summary>
    /// O oră a locului, fără fus („2026-10-23 15:30:00”), după fusul dat (IANA), în ora României.
    /// Traqo dă fusul doar când îl știe; fără el, ora rămâne cum e scrisă, ca oră a României.
    /// </summary>
    private static DateTimeOffset? Local(JsonNode? node, JsonNode? zone)
    {
        if (Text(node) is not { } text || !DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            return null;
        }
        var place = Text(zone) is { } id && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var found) ? found : RomanianClock.TimeZone;
        var time = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

        return RomanianClock.Of(new DateTimeOffset(time, place.GetUtcOffset(time)));
    }

    private static IEnumerable<JsonObject> Rows(JsonNode? table) => table is JsonArray rows ? rows.OfType<JsonObject>() : [];

    // Traqo dă unele valori când ca text, când ca număr („51.92” și 51.92, 1 și true)
    private static string? Text(JsonNode? node) => node is JsonValue value
        ? value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>().Trim() is { Length: > 0 } text ? text : null,
            JsonValueKind.Number => value.ToJsonString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        }
        : null;

    private static double? Number(JsonNode? node) =>
        double.TryParse(Text(node), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>Tabelele de referință ale răspunsului: IMO-ul navelor (după vessel_id) și locul porturilor (după cod).</summary>
    private sealed record Tables(Dictionary<string, string?> Imo, Dictionary<string, Point> Places)
    {
        /// <summary>Portul, cu locul din tabelul porturilor sau, fără el, cel dat.</summary>
        public Port? Place(string? code, string? name, Point? location) =>
            code is null && name is null ? null : new Port(code ?? "", name ?? code!, (code is null ? null : Places.GetValueOrDefault(code)) ?? location);
    }
}
