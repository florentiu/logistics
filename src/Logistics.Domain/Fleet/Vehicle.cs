namespace Logistics.Domain.Fleet;

/// <summary>O mașină din flota proprie. Spațiul de încărcare e în cm.</summary>
public sealed record Vehicle(string Id, string Plate, string Type, int CargoL, int CargoW, int CargoH, string? Driver = null)
{
    public double CapacityM3 => (double)CargoL * CargoW * CargoH / 1e6;
}
