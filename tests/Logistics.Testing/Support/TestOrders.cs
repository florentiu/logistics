using Logistics.Domain.Geo;
using Logistics.Domain.Orders;
using Logistics.Domain.Shared;

namespace Logistics.Tests.Support;

/// <summary>Comenzi mici, scrise de mână, pentru testele regulilor (depozitul e în București).</summary>
public static class TestOrders
{
    /// <summary>O comandă în localitatea dată, cu <paramref name="boxes"/> colete (implicit cutii de 60 × 40 × 40 cm, 0,096 m³).</summary>
    public static Order Order(string number, string city, int boxes = 1, Package? package = null)
    {
        var place = Locations.City(city) ?? throw new ArgumentException($"Nu există localitatea {city}.", nameof(city));

        return new Order(
            number: number,
            receivedAt: new DateTime(2026, 11, 18, 10, 0, 0),
            client: $"Client {number}",
            clientCui: null,
            street: null,
            streetNo: null,
            postalCode: null,
            city: place.Name,
            county: place.County,
            zone: place.Zone,
            point: place.Point,
            packages: Enumerable.Repeat(package ?? new Package(60, 40, 40, 7), boxes));
    }

    /// <summary>
    /// O comandă ca din ERP: ora primirii (ora României, „2026-11-19 09:00:00”), coletele și
    /// liniile de marfă ca JSON (l, w, h în cm și kg; sku, name, qty), în localitatea dată.
    /// </summary>
    public static Order FromErp(string number, string receivedAt, string packages, string? lines = null, string city = "București", string client = "")
    {
        var place = Locations.City(city) ?? throw new ArgumentException($"Nu există localitatea {city}.", nameof(city));

        return new Order(
            number: number,
            receivedAt: DateTime.ParseExact(receivedAt, "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
            client: client.Length > 0 ? client : $"Client {number}",
            clientCui: null,
            street: null,
            streetNo: null,
            postalCode: null,
            city: place.Name,
            county: place.County,
            zone: place.Zone,
            point: place.Point,
            packages: DocumentJson.Read<List<Package>>(packages),
            lines: lines is null ? null : DocumentJson.Read<List<OrderLine>>(lines));
    }

    /// <summary>Depozitul testelor (București), ca punct.</summary>
    public static Point DepotPoint => Locations.City("București")!.Point;
}
