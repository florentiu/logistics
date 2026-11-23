namespace Logistics.Shipping.Domain;

/// <summary>Un pas din drumul unei expedieri: starea, când și de unde a venit (de mână, din plan, de la transportator).</summary>
public sealed record ShipmentEvent(DateTimeOffset At, ShipmentStatus Status, string Note = "", ShipmentEventSource Source = ShipmentEventSource.Manual);

/// <summary>De unde a venit un pas al expedierii.</summary>
public enum ShipmentEventSource
{
    /// <summary>De mână, din pagină.</summary>
    Manual,

    /// <summary>Din planul confirmat.</summary>
    Plan,

    /// <summary>De la transportator (integrare, webhook, urmărire).</summary>
    Carrier,
}

public static class ShipmentEventSourceExtensions
{
    extension(ShipmentEventSource source)
    {
        /// <summary>Cheia salvată („carrier”).</summary>
        public string Value => source switch
        {
            ShipmentEventSource.Manual => "manual",
            ShipmentEventSource.Plan => "plan",
            ShipmentEventSource.Carrier => "carrier",
            _ => throw new ArgumentOutOfRangeException(nameof(source)),
        };
    }

    extension(ShipmentEventSource)
    {
        public static ShipmentEventSource? TryFrom(string value) => value switch
        {
            "manual" => ShipmentEventSource.Manual,
            "plan" => ShipmentEventSource.Plan,
            "carrier" => ShipmentEventSource.Carrier,
            _ => null,
        };
    }
}
