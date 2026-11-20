using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tms.Geo;
using Tms.Shared;

namespace Tms.Orders;

/// <summary>
/// O comandă primită: cine, unde și ce colete are. Totalurile (kg, m³, colete, palet) se
/// calculează o dată, la construire.
/// </summary>
public sealed record Order
{
    private static readonly JsonElement NoLines = JsonSerializer.SerializeToElement(Array.Empty<object>());

    /// <param name="number">Numărul comenzii (CMD-30001).</param>
    /// <param name="receivedAt">Când a intrat, ora României.</param>
    /// <param name="client">Clientul.</param>
    /// <param name="clientCui">CUI-ul clientului, dacă e firmă.</param>
    /// <param name="street">Strada livrării.</param>
    /// <param name="streetNo">Numărul.</param>
    /// <param name="postalCode">Codul poștal.</param>
    /// <param name="city">Localitatea.</param>
    /// <param name="county">Județul (indicativul).</param>
    /// <param name="zone">Zona de livrare.</param>
    /// <param name="point">Unde se livrează.</param>
    /// <param name="packages">Coletele.</param>
    /// <param name="lines">
    /// Liniile de marfă, cum vin din ERP: sku (codul produsului, pentru culegere), cn, name,
    /// qty, unit, netKg, grossKg, valueLei (pragul UIT de pe foi). Se păstrează întocmai.
    /// </param>
    /// <param name="phone">Telefonul de contact al livrării (din ERP; îl cer curierii).</param>
    /// <param name="email">E-mailul de contact.</param>
    public Order(
        string number,
        DateTime receivedAt,
        string client,
        string? clientCui,
        string? street,
        string? streetNo,
        string? postalCode,
        string city,
        string county,
        string zone,
        Point point,
        IEnumerable<Package> packages,
        JsonElement? lines = null,
        string? phone = null,
        string? email = null)
    {
        Number = number;
        ReceivedAt = receivedAt;
        Client = client;
        ClientCui = clientCui;
        Street = street;
        StreetNo = streetNo;
        PostalCode = postalCode;
        City = city;
        County = county;
        Zone = zone;
        Point = point;
        Packages = [.. packages];
        Lines = lines is { ValueKind: JsonValueKind.Array } list ? list.Clone() : NoLines;
        Phone = phone;
        Email = email;

        Kg = Packages.Sum(p => p.Kg);
        M3 = Packages.Sum(p => p.VolumeCm3) / 1e6;
        Parcels = Packages.Count;
        HasPallet = Packages.Any(p => p.IsPallet);
    }

    public string Number { get; }

    public DateTime ReceivedAt { get; }

    public string Client { get; }

    public string? ClientCui { get; }

    public string? Street { get; }

    public string? StreetNo { get; }

    public string? PostalCode { get; }

    public string City { get; }

    public string County { get; }

    public string Zone { get; }

    public Point Point { get; }

    public IReadOnlyList<Package> Packages { get; }

    /// <summary>O listă JSON, care nu se mai schimbă.</summary>
    public JsonElement Lines { get; }

    public string? Phone { get; }

    public string? Email { get; }

    public double Kg { get; }

    public double M3 { get; }

    public int Parcels { get; }

    public bool HasPallet { get; }

    /// <summary>
    /// Din rândul tabelei de comenzi (vezi <see cref="IOrderRepository"/>); packages și lines
    /// sunt JSON.
    /// </summary>
    public static Order FromRow(Row row) => new(
        number: row.GetString("number"),
        receivedAt: row.GetDateTime("received_at"),
        client: row.GetString("client"),
        clientCui: row.GetStringOrNull("client_cui"),
        street: row.GetStringOrNull("street"),
        streetNo: row.GetStringOrNull("street_no"),
        postalCode: row.GetStringOrNull("postal_code"),
        city: row.GetString("city"),
        county: row.GetString("county"),
        zone: row.GetString("zone"),
        point: new Point(row.GetDouble("lat"), row.GetDouble("lng")),
        packages: (row.GetJsonOrNull("packages") ?? NoLines).Items().Select(Package.FromArray),
        lines: row.GetJsonOrNull("lines"),
        phone: row.GetStringOrNull("phone") is { Length: > 0 } phone ? phone : null,
        email: row.GetStringOrNull("email") is { Length: > 0 } email ? email : null);

    /// <summary>
    /// Produsele de cules: liniile cu cod de produs (SKU) din ERP, cu cantitatea lor. Liniile
    /// fără cod (comenzi vechi sau fără nomenclator) nu se culeg din depozit.
    /// </summary>
    public IReadOnlyList<OrderProduct> Products() =>
    [
        .. from line in Lines.Items()
           let sku = line.Field("sku")
           let quantity = line.Field("qty").ReadDouble(fallback: double.NaN)
           where sku.ValueKind == JsonValueKind.String && sku.GetString() is { Length: > 0 } && quantity > 0
           let name = line.Field("name")
           select new OrderProduct(
               sku.GetString()!,
               name.ValueKind == JsonValueKind.String ? name.GetString()! : sku.GetString()!,
               quantity),
    ];

    /// <summary>Ora primirii, pentru oameni: „14:05” azi, „ieri 14:05”, altfel „16.11 14:05”.</summary>
    public string ReceivedLabel(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, RomanianClock.TimeZone).DateTime);
        var day = DateOnly.FromDateTime(ReceivedAt);
        var prefix = day == today ? ""
            : day == today.AddDays(-1) ? "ieri "
            : day.ToString("dd.MM ", CultureInfo.InvariantCulture);

        return prefix + ReceivedAt.ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    /// <summary>Forma din JSON-ul planului.</summary>
    public JsonObject ToJson(DateTimeOffset now) => new()
    {
        ["id"] = Number,
        ["receivedAt"] = ReceivedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        ["time"] = ReceivedLabel(now),
        ["client"] = Client,
        ["clientCui"] = ClientCui,
        ["street"] = Street,
        ["streetNo"] = StreetNo,
        ["postalCode"] = PostalCode,
        ["lines"] = JsonArray.Create(Lines),
        ["city"] = City,
        ["county"] = County,
        ["zone"] = Zone,
        ["lat"] = Point.Lat,
        ["lng"] = Point.Lng,
        ["packages"] = new JsonArray([.. Packages.Select(p => (JsonNode?)p.ToJson())]),
        ["kg"] = Kg,
        ["m3"] = M3,
        ["parcels"] = Parcels,
        ["hasPallet"] = HasPallet,
    };
}
