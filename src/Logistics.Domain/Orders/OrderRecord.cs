using Logistics.Domain.Geo;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Orders;

/// <summary>
/// O comandă cum e păstrată (un rând din tabela orders): cum a venit din ERP, cu pachetele și
/// liniile ca documente json. O dau căutarea (<see cref="IOrderSearch"/>) și repository-ul.
/// </summary>
public sealed record OrderRecord
{
    public required string Number { get; init; }

    /// <summary>Când a intrat (în ora României).</summary>
    public DateTimeOffset ReceivedAt { get; init; }

    public required string Client { get; init; }

    public string? ClientCui { get; init; }

    public string? Street { get; init; }

    public string? StreetNo { get; init; }

    public string? PostalCode { get; init; }

    public required string City { get; init; }

    public required string County { get; init; }

    public required string Zone { get; init; }

    public double Lat { get; init; }

    public double Lng { get; init; }

    public int Parcels { get; init; }

    public double WeightKg { get; init; }

    public double VolumeM3 { get; init; }

    /// <summary>Coletele (l, w, h în cm și kg), json.</summary>
    public string Packages { get; init; } = "[]";

    /// <summary>Liniile de marfă, json.</summary>
    public string? Lines { get; init; }

    public string? Phone { get; init; }

    public string? Email { get; init; }

    /// <summary>Comanda din domeniu; ora primirii e ora României.</summary>
    public Order ToOrder() => new(
        number: Number,
        receivedAt: ReceivedAt.DateTime,
        client: Client,
        clientCui: ClientCui,
        street: Street,
        streetNo: StreetNo,
        postalCode: PostalCode,
        city: City,
        county: County,
        zone: Zone,
        point: new Point(Lat, Lng),
        packages: DocumentJson.Read<List<Package>>(Packages),
        lines: Lines is null ? null : DocumentJson.Read<List<OrderLine>>(Lines),
        phone: Phone is { Length: > 0 } ? Phone : null,
        email: Email is { Length: > 0 } ? Email : null);
}
