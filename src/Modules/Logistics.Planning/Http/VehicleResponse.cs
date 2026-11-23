using Logistics.Fleet.Domain;

namespace Logistics.Planning.Http;

public sealed record CargoResponse(int L, int W, int H);

public sealed record VehicleResponse(string Id, string Plate, string Type, CargoResponse Cargo, string? Driver)
{
    public static VehicleResponse From(Vehicle vehicle) => new(
        vehicle.Id, vehicle.Plate, vehicle.Type,
        new CargoResponse(vehicle.CargoL, vehicle.CargoW, vehicle.CargoH),
        vehicle.Driver);
}
