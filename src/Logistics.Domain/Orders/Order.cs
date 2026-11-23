using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.Geo;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Orders;

/// <summary>
/// O comandă primită: cine, unde și ce colete are. Totalurile (kg, m³, colete, palet) se
/// calculează o dată, la construire.
/// </summary>
public sealed record Order
{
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
    /// <param name="lines">Liniile de marfă, cum vin din ERP (<see cref="OrderLine"/>).</param>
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
        IEnumerable<OrderLine>? lines = null,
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
        Lines = [.. lines ?? []];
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

    public IReadOnlyList<OrderLine> Lines { get; }

    public string? Phone { get; }

    public string? Email { get; }

    public double Kg { get; }

    public double M3 { get; }

    public int Parcels { get; }

    public bool HasPallet { get; }

    /// <summary>
    /// Produsele de cules: liniile cu cod de produs (SKU) din ERP, cu cantitatea lor. Liniile
    /// fără cod (comenzi vechi sau fără nomenclator) nu se culeg din depozit.
    /// </summary>
    public IReadOnlyList<OrderProduct> Products() =>
    [
        .. from line in Lines
           where line.Sku is { Length: > 0 } && line.Qty > 0
           select new OrderProduct(line.Sku!, line.Name ?? line.Sku!, line.Qty),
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
        ["receivedAt"] = RomanianClock.At(ReceivedAt),
        ["time"] = ReceivedLabel(now),
        ["client"] = Client,
        ["clientCui"] = ClientCui,
        ["street"] = Street,
        ["streetNo"] = StreetNo,
        ["postalCode"] = PostalCode,
        ["lines"] = JsonSerializer.SerializeToNode(Lines, DocumentJson.Options),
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
