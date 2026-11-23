using System.Globalization;
using System.Text.Json;
using Logistics.Domain.Fleet;
using Logistics.Domain.Geo;
using Logistics.Domain.Orders;
using Logistics.Domain.Settings;
using Logistics.Domain.Shared;

namespace Logistics.Tests.Support;

/// <summary>
/// Datele fixe ale testelor (tests/Support/fixtures/, în forma tabelelor vehicles și orders): 3
/// dube și comenzile din 12–18.11.2026, până la 17:00. Planul zilei fixe = comenzile de la
/// 17.11, 16:00 până la 18.11, 16:00.
/// </summary>
public static class TestData
{
    /// <summary>18.11.2026, 17:00, ora României.</summary>
    public static readonly DateTime Now = new(2026, 11, 18, 17, 0, 0);

    private static readonly JsonSerializerOptions Columns = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <summary>Mașinile flotei, în ordinea din flotă.</summary>
    public static IReadOnlyList<Vehicle> Fleet() =>
    [
        .. Read<VehicleFixture>("fleet")
            .OrderBy(v => v.Sort)
            .Select(v => new Vehicle(v.Id, v.Plate, v.Type, v.CargoL, v.CargoW, v.CargoH, v.Driver)),
    ];

    /// <summary>Comenzile, în ordinea primirii.</summary>
    /// <param name="phone">Telefonul de contact pus pe toate (vine din ERP), sau fără telefon.</param>
    public static IReadOnlyList<Order> Orders(string? phone = null) =>
    [
        .. Read<OrderFixture>("orders")
            .Select(o => new Order(
                number: o.Number,
                receivedAt: DateTime.ParseExact(o.ReceivedAt, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                client: o.Client,
                clientCui: o.ClientCui,
                street: o.Street,
                streetNo: o.StreetNo,
                postalCode: o.PostalCode,
                city: o.City,
                county: o.County,
                zone: o.Zone,
                point: new Point(o.Lat, o.Lng),
                packages: DocumentJson.Read<List<Package>>(o.Packages),
                lines: o.Lines is { } lines ? DocumentJson.Read<List<OrderLine>>(lines) : null,
                phone: phone))
            .OrderBy(o => o.ReceivedAt),
    ];

    /// <summary>Firma de test, cu toate datele (expeditorul de pe foi).</summary>
    public static Company Company() =>
        new(Name: "Firma Test SRL", Cui: "12345678", Street: "Str. Depozitului", Number: "7", PostalCode: "010101");

    private static List<T> Read<T>(string name) =>
        JsonSerializer.Deserialize<List<T>>(File.ReadAllText(Path.Combine(Repository.Root, "tests", "Support", "fixtures", $"{name}.json")), Columns)
        ?? throw new InvalidDataException($"Fișierul fix {name}.json e gol.");

    /// <summary>Un rând din fleet.json.</summary>
    private sealed record VehicleFixture(string Id, string Plate, string Type, int CargoL, int CargoW, int CargoH, string? Driver, int Sort);

    /// <summary>Un rând din orders.json: ora primirii e ora României, fără fus, cum vine din ERP.</summary>
    private sealed record OrderFixture(
        string Number,
        string ReceivedAt,
        string Client,
        string? ClientCui,
        string? Street,
        string? StreetNo,
        string? PostalCode,
        string City,
        string County,
        string Zone,
        double Lat,
        double Lng,
        JsonElement Packages,
        JsonElement? Lines);
}
