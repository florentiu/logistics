using Logistics.Domain.Fleet;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Fleet;

/// <summary>O mașină a firmei (tabela vehicles): spațiul de încărcare în cm, sarcina în kg, locul în listă (<see cref="Sort"/>).</summary>
internal sealed class VehicleRow
{
    public required string Id { get; set; }

    public required string Plate { get; set; }

    public required string Type { get; set; }

    public int CargoL { get; set; }

    public int CargoW { get; set; }

    public int CargoH { get; set; }

    public int Payload { get; set; }

    public string? Driver { get; set; }

    public int Sort { get; set; }

    public Vehicle ToVehicle() => new(Id, Plate, Type, CargoL, CargoW, CargoH, Driver);

    internal sealed class Table : IEntityTypeConfiguration<VehicleRow>
    {
        public void Configure(EntityTypeBuilder<VehicleRow> vehicle)
        {
            vehicle.ToTable("vehicles");
            vehicle.HasKey(row => row.Id);
            vehicle.Property(row => row.Id).HasMaxLength(10);
            vehicle.Property(row => row.Plate).HasMaxLength(20);
            vehicle.Property(row => row.Type).HasMaxLength(40);
            vehicle.Property(row => row.Driver).HasMaxLength(80);
        }
    }
}
