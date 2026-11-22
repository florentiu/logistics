using Logistics.Fleet;

namespace Logistics.Web.Http;

internal sealed record CargoResponse(int L, int W, int H);

internal sealed record VehicleResponse(string Id, string Plate, string Type, CargoResponse Cargo, string? Driver)
{
    public static VehicleResponse From(Vehicle vehicle) => new(
        vehicle.Id, vehicle.Plate, vehicle.Type,
        new CargoResponse(vehicle.CargoL, vehicle.CargoW, vehicle.CargoH),
        vehicle.Driver);
}
