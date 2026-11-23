using Logistics.Domain.Orders;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Orders;

/// <summary>
/// O comandă venită din ERP (tabela orders), cu pachetele și liniile ca text json. <see cref="Id"/>
/// e dat de bază, în ordinea în care au fost primite; numărul comenzii e unic.
/// </summary>
internal sealed class OrderRow
{
    public long Id { get; set; }

    public required string Number { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    public required string Client { get; set; }

    public string? ClientCui { get; set; }

    public string? Street { get; set; }

    public string? StreetNo { get; set; }

    public string? PostalCode { get; set; }

    public required string City { get; set; }

    public required string County { get; set; }

    public required string Zone { get; set; }

    public double Lat { get; set; }

    public double Lng { get; set; }

    public int Parcels { get; set; }

    public double WeightKg { get; set; }

    public double VolumeM3 { get; set; }

    /// <summary>Coletele (l, w, h în cm și kg), json.</summary>
    public string Packages { get; set; } = "[]";

    /// <summary>Liniile de marfă, json.</summary>
    public string? Lines { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    /// <summary>Comanda cum a venit din ERP, ca în domeniu.</summary>
    public OrderRecord ToRecord() => new()
    {
        Number = Number,
        ReceivedAt = ReceivedAt,
        Client = Client,
        ClientCui = ClientCui,
        Street = Street,
        StreetNo = StreetNo,
        PostalCode = PostalCode,
        City = City,
        County = County,
        Zone = Zone,
        Lat = Lat,
        Lng = Lng,
        Parcels = Parcels,
        WeightKg = WeightKg,
        VolumeM3 = VolumeM3,
        Packages = Packages,
        Lines = Lines,
        Phone = Phone,
        Email = Email,
    };

    internal sealed class Table : IEntityTypeConfiguration<OrderRow>
    {
        public void Configure(EntityTypeBuilder<OrderRow> order)
        {
            order.ToTable("orders");
            order.Property(row => row.Number).HasMaxLength(20);
            order.Property(row => row.Client).HasMaxLength(120);
            order.Property(row => row.ClientCui).HasMaxLength(20);
            order.Property(row => row.Street).HasMaxLength(100);
            order.Property(row => row.StreetNo).HasMaxLength(20);
            order.Property(row => row.PostalCode).HasMaxLength(10);
            order.Property(row => row.City).HasMaxLength(60);
            order.Property(row => row.County).HasMaxLength(4);
            order.Property(row => row.Zone).HasMaxLength(40);
            order.Property(row => row.Phone).HasMaxLength(30);
            order.Property(row => row.Email).HasMaxLength(120);
            order.HasIndex(row => row.Number).IsUnique();
            order.HasIndex(row => row.ReceivedAt);
            order.HasIndex(row => row.Zone);
        }
    }
}
