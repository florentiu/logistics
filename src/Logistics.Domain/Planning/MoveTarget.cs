using Logistics.Domain.Settings.Transport;

namespace Logistics.Domain.Planning;

/// <summary>
/// Unde a mutat dispecerul o comandă: neplanificată, în flotă, pe o anumită mașină
/// („vehicle:v1”) sau la un transportator (cheia lui, „platforma”). Se salvează ca text
/// (<see cref="ToString"/>).
/// </summary>
public sealed record MoveTarget
{
    private const string VehiclePrefix = "vehicle:";

    private MoveTarget(Method method, string? vehicleId = null, string? carrierId = null)
    {
        Method = method;
        VehicleId = vehicleId;
        CarrierId = carrierId;
    }

    public Method Method { get; }

    public string? VehicleId { get; }

    public string? CarrierId { get; }

    /// <summary>Neplanificată sau în flotă (pentru curierat: <see cref="ToCarrier"/>).</summary>
    public static MoveTarget ToMethod(Method method) => new(method);

    public static MoveTarget ToVehicle(string id) => new(Method.Flota, id);

    public static MoveTarget ToCarrier(string id) => new(Method.Curierat, null, id);

    /// <summary>Din textul salvat („flota”, „vehicle:v1”, „curier”); null dacă nu e o destinație.</summary>
    public static MoveTarget? Parse(string value)
    {
        if (value.StartsWith(VehiclePrefix, StringComparison.Ordinal))
        {
            var id = value[VehiclePrefix.Length..];

            return id != "" ? ToVehicle(id) : null;
        }
        if (Method.TryFrom(value) is { } method)
        {
            return method != Method.Curierat ? ToMethod(method) : null;
        }

        return Carrier.IsValidId(value) ? ToCarrier(value) : null;
    }

    public override string ToString() => VehicleId is not null ? VehiclePrefix + VehicleId : CarrierId ?? Method.Value;
}
