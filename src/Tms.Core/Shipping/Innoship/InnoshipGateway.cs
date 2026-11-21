using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tms.Shared;
using Tms.Shipping.Gateway;

namespace Tms.Shipping.Innoship;

/// <summary>
/// Innoship (platformă de curierat, mai mulți curieri printr-un singur API), după documentația
/// lor: POST /api/Order dă AWB-ul, /api/Label eticheta PDF, DELETE /api/Order îl anulează, iar
/// urmărirea e pe query.innoship.com. Autentificarea: antetele X-Api-Key și api-version.
/// </summary>
public sealed class InnoshipGateway(IHttpTransport http, InnoshipConfig config) : ICarrierGateway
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
            ["totalWeight"] = Rounding.Round(request.TotalKg, 2),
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

        var data = Expect(await http.SendAsync("POST", Url(config.Api, "/api/Order"), Headers(), body, cancellationToken).ConfigureAwait(false), "Innoship nu a generat AWB-ul");
        var awb = (data as JsonObject)?["courierShipmentId"].ReadString() ?? "";
        if (awb == "")
        {
            throw new GatewayException("Innoship nu a trimis AWB-ul în răspuns.");
        }

        return new Booking(
            Awb: awb,
            TrackingUrl: data!["trackPageUrl"] is JsonValue url && url.GetValueKind() == JsonValueKind.String ? url.GetValue<string>() : null,
            ExternalRef: data["courier"] is { } courier && courier.GetValueKind() != JsonValueKind.Null ? courier.ReadString() : null);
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
        var data = Expect(
            await http.SendAsync("DELETE", Url(config.Api, $"/api/Order/{Courier(shipment)}/awb/{shipment.Awb}"), Headers(), cancellationToken: cancellationToken).ConfigureAwait(false),
            "Innoship nu a anulat AWB-ul");
        if (data is JsonObject result && result["success"] is JsonValue success && success.GetValueKind() == JsonValueKind.False)
        {
            var message = result["message"] is JsonValue text && text.GetValueKind() == JsonValueKind.String ? text.GetValue<string>() : "fără motiv.";
            throw new GatewayException($"Innoship nu a anulat AWB-ul: {message}");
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
                var data = Expect(
                    await http.SendAsync("POST", Url(config.Query, "/api/Track/by-awb/with-return"), Headers(), body, cancellationToken).ConfigureAwait(false),
                    "Innoship nu a dat urmărirea");
                updates.AddRange(UpdatesFrom(data));
            }
        }

        return updates;
    }

    /// <summary>
    /// Stările din răspunsul de urmărire sau din webhook (aceeași formă: o listă cu shipmentAwb,
    /// currentStatusId, currentStatus, history). Ce nu se poate traduce se lasă deoparte.
    /// </summary>
    public static IReadOnlyList<TrackingUpdate> UpdatesFrom(JsonNode? items)
    {
        var updates = new List<TrackingUpdate>();
        foreach (var item in Values(items).OfType<JsonObject>())
        {
            var awb = item["shipmentAwb"];
            if (awb is not JsonValue || awb.GetValueKind() is JsonValueKind.Null || !item["currentStatusId"].IsNumeric)
            {
                continue;
            }
            if (InnoshipStatus.ToStatus(item["currentStatusId"].ReadInt32()) is not { } status)
            {
                continue;
            }
            var last = Values(item["history"]).LastOrDefault() as JsonObject;
            updates.Add(new TrackingUpdate(
                Awb: awb.ReadString(),
                Status: status,
                At: Date(last?["eventDate"]),
                Note: item["currentStatus"] is JsonValue note && note.GetValueKind() == JsonValueKind.String ? note.GetValue<string>() : ""));
        }

        return updates;
    }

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
    private static JsonNode? Expect(HttpResponse response, string what)
    {
        if (response.Ok)
        {
            return response.Json();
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
        var data = response.Json() as JsonObject;
        var reason = data?["message"] ?? data?["title"] ?? data?["error"];
        var text = reason is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;
        if (data?["errors"] is JsonObject or JsonArray)
        {
            text = string.Join(" ", Values(data["errors"]).Select(e => e is JsonArray list ? string.Join(" ", list.Select(x => x.ReadString())) : e.ReadString()));
        }

        throw new GatewayException(what + (!string.IsNullOrEmpty(text) ? $": {text}" : string.Create(CultureInfo.InvariantCulture, $" (eroare {response.Status}).")));
    }

    /// <summary>Valorile unei liste sau ale unui obiect JSON (ca foreach pe un array din PHP).</summary>
    private static IEnumerable<JsonNode?> Values(JsonNode? node) => node switch
    {
        JsonArray list => list,
        JsonObject map => map.Select(p => p.Value),
        _ => [],
    };

    /// <summary>
    /// Data evenimentului (ISO 8601, de obicei în UTC), trecută în ora României; null dacă
    /// lipsește: atunci contează ora primirii.
    /// </summary>
    private static DateTimeOffset? Date(JsonNode? value) =>
        value.ReadString() is { Length: > 0 } text
        && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? TimeZoneInfo.ConvertTime(date, RomanianClock.TimeZone)
            : null;

    private static Uri Url(Uri root, string path) => new(root.AbsoluteUri.TrimEnd('/') + path);
}
