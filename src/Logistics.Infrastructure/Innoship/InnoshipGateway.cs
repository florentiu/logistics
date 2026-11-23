using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Logistics.Domain.Shared;
using Logistics.Domain.Shipping;
using Logistics.Domain.Shipping.Gateway;
using Logistics.Infrastructure.Http;

namespace Logistics.Infrastructure.Innoship;

/// <summary>
/// Innoship (platformă de curierat, mai mulți curieri printr-un singur API), după documentația
/// lor: POST /api/Order dă AWB-ul, /api/Label eticheta PDF, DELETE /api/Order îl anulează, iar
/// urmărirea e pe query.innoship.com. Autentificarea: antetele X-Api-Key și api-version.
/// </summary>
internal sealed class InnoshipGateway(IHttpTransport http, InnoshipConfig config) : ICarrierGateway
{
    private const string Version = "1.0";

    public async Task<Booking> BookAsync(ShipmentRequest request, CancellationToken cancellationToken = default)
    {
        var order = request.Shipment.OrderNumber;
        var body = new JsonObject { ["serviceId"] = config.ServiceId };
        if (config.CourierId is { } courierId)
        {
            body["courierId"] = courierId; // fără curier: alege Innoship
        }
        body["shipmentDate"] = request.Shipment.PlanDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        body["externalClientLocation"] = config.Location;
        body["externalOrderId"] = order;
        body["payment"] = "Sender";
        body["addressTo"] = new JsonObject
        {
            ["name"] = request.To.Name,
            ["contactPerson"] = request.To.Contact,
            ["country"] = request.To.Country,
            ["countyName"] = request.To.County,
            ["localityName"] = request.To.City,
            ["addressText"] = request.To.Street,
            ["postalCode"] = request.To.PostalCode,
            ["phone"] = request.To.Phone,
            ["email"] = request.To.Email,
        };
        body["content"] = new JsonObject
        {
            ["parcelsCount"] = request.Parcels.Count,
            ["totalWeight"] = Math.Round(request.TotalKg, 2, MidpointRounding.AwayFromZero),
            ["contents"] = request.Contents,
            ["parcels"] = new JsonArray([.. request.Parcels.Select((p, i) => (JsonNode?)new JsonObject
            {
                ["sequenceNo"] = i + 1,
                ["size"] = new JsonObject { ["width"] = p.W, ["height"] = p.H, ["length"] = p.L },
                ["weight"] = p.Kg,
                ["type"] = "Parcel",
                ["reference1"] = string.Create(CultureInfo.InvariantCulture, $"{order}-{i + 1:00}"),
            })]),
        };
        body["extra"] = new JsonObject { ["reference1"] = order };

        var answer = Expect(await http.SendAsync("POST", Url(config.Api, "/api/Order"), Headers(), body, cancellationToken).ConfigureAwait(false), "Innoship nu a generat AWB-ul")
            .Read<BookingAnswer>();
        if (answer is not { CourierShipmentId: { Length: > 0 } awb })
        {
            // a răspuns că a mers, dar fără un AWB care se poate citi: poate l-a generat, deci nu e un refuz
            throw new UncertainGatewayException("Innoship a răspuns fără un AWB care se poate citi.");
        }

        return new Booking(Awb: awb, TrackingUrl: answer.TrackPageUrl, ExternalRef: answer.Courier?.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<LabelFile> LabelAsync(Shipment shipment, CancellationToken cancellationToken = default)
    {
        var query = string.Join("&", new[] { ("type", "PDF"), ("format", "A6"), ("useFile", "true"), ("externalLocationId", config.Location) }
            .Select(p => $"{WebUtility.UrlEncode(p.Item1)}={WebUtility.UrlEncode(p.Item2)}"));
        var response = await http.SendAsync(
            "GET",
            Url(config.Api, $"/api/Label/by-courier/{Courier(shipment)}/awb/{shipment.Awb}?{query}"),
            Headers("application/pdf"),
            cancellationToken: cancellationToken).ConfigureAwait(false);
        Expect(response, "Innoship nu a dat eticheta");

        return new LabelFile(response.Content, response.ContentType != "" ? response.ContentType : "application/pdf", $"awb-{shipment.Awb}.pdf");
    }

    public async Task CancelAsync(Shipment shipment, CancellationToken cancellationToken = default)
    {
        var answer = Expect(
            await http.SendAsync("DELETE", Url(config.Api, $"/api/Order/{Courier(shipment)}/awb/{shipment.Awb}"), Headers(), cancellationToken: cancellationToken).ConfigureAwait(false),
            "Innoship nu a anulat AWB-ul").Read<CancelAnswer>();
        if (answer is { Success: false })
        {
            throw new GatewayException($"Innoship nu a anulat AWB-ul: {answer.Message ?? "fără motiv."}");
        }
    }

    public async Task<IReadOnlyList<TrackingUpdate>> TrackAsync(IReadOnlyList<Shipment> shipments, CancellationToken cancellationToken = default)
    {
        var byCourier = new OrderedDictionary<string, List<string>>();
        foreach (var shipment in shipments)
        {
            if (shipment is { Awb: { } awb, ExternalRef: { } courier })
            {
                if (!byCourier.TryGetValue(courier, out var awbs))
                {
                    byCourier[courier] = awbs = [];
                }
                awbs.Add(awb);
            }
        }

        var updates = new List<TrackingUpdate>();
        foreach (var (courier, awbs) in byCourier)
        {
            foreach (var chunk in awbs.Chunk(200)) // cel mult 200 de AWB-uri pe cerere
            {
                var body = new JsonObject
                {
                    ["courier"] = int.TryParse(courier, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : 0,
                    ["awbList"] = new JsonArray([.. chunk.Select(a => (JsonNode?)a)]),
                };
                var answer = Expect(
                    await http.SendAsync("POST", Url(config.Query, "/api/Track/by-awb/with-return"), Headers(), body, cancellationToken).ConfigureAwait(false),
                    "Innoship nu a dat urmărirea");
                updates.AddRange(UpdatesFrom(answer.Json() is { } json ? TrackingFrom(json) : []));
            }
        }

        return updates;
    }

    /// <summary>
    /// Expedierile din răspunsul de urmărire sau din webhook: o listă, sau o singură expediere (în
    /// webhook). Una care nu are forma așteptată se lasă deoparte; celelalte rămân.
    /// </summary>
    public static IReadOnlyList<InnoshipTracking> TrackingFrom(JsonNode json)
    {
        JsonNode?[] items = json is JsonArray list ? [.. list] : [json];
        var tracking = new List<InnoshipTracking>();
        foreach (var item in items)
        {
            try
            {
                if (item?.Deserialize<InnoshipTracking>(DocumentJson.Options) is { } read)
                {
                    tracking.Add(read);
                }
            }
            catch (JsonException)
            {
                // o expediere cu alt fel de câmpuri: fără ea
            }
        }

        return tracking;
    }

    /// <summary>
    /// Stările din răspunsul de urmărire sau din webhook (aceeași formă, <see cref="InnoshipTracking"/>).
    /// Ce nu se poate traduce (fără AWB, o stare necunoscută) se lasă deoparte.
    /// </summary>
    public static IReadOnlyList<TrackingUpdate> UpdatesFrom(IEnumerable<InnoshipTracking> items) =>
    [
        .. from item in items
           where item.ShipmentAwb is { Length: > 0 } && item.CurrentStatusId is not null
           let status = InnoshipStatus.ToStatus(item.CurrentStatusId!.Value)
           where status is not null
           select new TrackingUpdate(
               Awb: item.ShipmentAwb!,
               Status: status.Value,
               At: Date(item.History is [.., var last] ? last.EventDate : null),
               Note: item.CurrentStatus ?? ""),
    ];

    private Dictionary<string, string> Headers(string accept = "application/json") => new()
    {
        ["X-Api-Key"] = config.ApiKey,
        ["api-version"] = Version,
        ["Accept"] = accept,
    };

    /// <summary>Curierul ales de Innoship la generarea AWB-ului (sau cel din configurare).</summary>
    private string Courier(Shipment shipment) =>
        (shipment.ExternalRef ?? config.CourierId?.ToString(CultureInfo.InvariantCulture)) is { } courier && shipment.Awb is not null
            ? courier
            : throw new GatewayException("Expedierea nu are un AWB Innoship.");

    /// <summary>
    /// Corpul răspunsului dacă e 2xx. Altfel: fără răspuns sau o eroare la Innoship (5xx) e
    /// <see cref="UncertainGatewayException"/> (poate a făcut-o, poate nu); un refuz (4xx) e
    /// <see cref="GatewayException"/>, cu motivul spus de Innoship.
    /// </summary>
    private static HttpResponse Expect(HttpResponse response, string what)
    {
        if (response.Ok)
        {
            return response;
        }
        // fără un răspuns clar, mesajul nu spune ce a făcut Innoship: nu se știe
        if (response.Status == 0)
        {
            throw new UncertainGatewayException("Innoship: serverul nu răspunde.");
        }
        if (response.Status >= 500)
        {
            throw new UncertainGatewayException(string.Create(CultureInfo.InvariantCulture, $"Innoship: eroare la server ({response.Status})."));
        }
        if (response.Status is 401 or 403)
        {
            throw new GatewayException($"{what}: cheia API nu e acceptată. Verifică-o în Setări → Transportatori.");
        }
        // motivul: un mesaj, sau erorile (pe câmp, ca în ProblemDetails, sau o listă)
        var refusal = response.Read<RefusalAnswer>();
        var errors = refusal?.Errors is { } listed ? Messages(listed).ToList() : [];
        var text = errors.Count > 0 ? string.Join(" ", errors) : refusal?.Message ?? refusal?.Title ?? refusal?.Error;

        throw new GatewayException(what + (!string.IsNullOrEmpty(text) ? $": {text}" : string.Create(CultureInfo.InvariantCulture, $" (eroare {response.Status}).")));
    }

    /// <summary>
    /// Data evenimentului (ISO 8601, de obicei în UTC; fără fus, UTC), trecută în ora României;
    /// null dacă lipsește: atunci contează ora primirii.
    /// </summary>
    private static DateTimeOffset? Date(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? RomanianClock.Of(date)
            : null;

    private static Uri Url(Uri root, string path) => new(root.AbsoluteUri.TrimEnd('/') + path);

    /// <summary>Textele din erorile unui refuz: câmp → mesaj sau mesaje, o listă de mesaje, sau obiecte cu <c>message</c>.</summary>
    private static IEnumerable<string> Messages(JsonElement errors) => errors.ValueKind switch
    {
        JsonValueKind.Object when errors.TryGetProperty("message", out var message) => Messages(message),
        JsonValueKind.Object => errors.EnumerateObject().SelectMany(field => Messages(field.Value)),
        JsonValueKind.Array => errors.EnumerateArray().SelectMany(Messages),
        JsonValueKind.String when errors.GetString() is { Length: > 0 } text => [text],
        _ => [],
    };
}

/// <summary>O expediere în răspunsul de urmărire și în webhook-ul Innoship.</summary>
internal sealed record InnoshipTracking(
    [property: JsonConverter(typeof(TextOrNumberConverter))] string? ShipmentAwb,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] int? CurrentStatusId,
    string? CurrentStatus,
    IReadOnlyList<InnoshipEvent>? History);

/// <summary>Un pas din istoricul unei expedieri Innoship (data în ISO 8601).</summary>
internal sealed record InnoshipEvent(string? EventDate);

/// <summary>Răspunsul la generarea AWB-ului.</summary>
internal sealed record BookingAnswer(
    [property: JsonConverter(typeof(TextOrNumberConverter))] string? CourierShipmentId,
    string? TrackPageUrl,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] int? Courier);

/// <summary>Răspunsul la anularea AWB-ului.</summary>
internal sealed record CancelAnswer(bool? Success, string? Message);

/// <summary>Un refuz (4xx): un mesaj, sau erorile (în orice formă: vezi <c>Messages</c>).</summary>
internal sealed record RefusalAnswer(string? Message, string? Title, string? Error, JsonElement? Errors);
