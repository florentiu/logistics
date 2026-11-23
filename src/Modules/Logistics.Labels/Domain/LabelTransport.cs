using Logistics.Orders.Domain;
using Logistics.Planning.Domain;
using Logistics.Settings.Domain.Transport;

namespace Logistics.Labels.Domain;

/// <summary>Cu ce pleacă coletele unei comenzi, cum scrie pe foaie.</summary>
/// <param name="Transport">Cu ce pleacă.</param>
/// <param name="Stop">Oprirea pe cursă.</param>
/// <param name="Trip">Cursa, la flotă.</param>
public sealed record LabelTransport(OrderTransport Transport, int? Stop = null, Trip? Trip = null)
{
    public static LabelTransport OnTrip(Trip trip, PlannedOrder stop) =>
        new(OrderTransport.By(Method.Flota, stop.Reason), stop.Stop, trip);

    public string Label => Transport switch
    {
        { IsTomorrow: true } => "Planul de mâine",
        { Method: Method.Neplanificat } => "De planificat", // pe foaie: încă de hotărât
        { Method: not null } => Transport.Label,
        _ => "—",
    };

    /// <summary>Blocul „transport” al foii; UIT-ul se cere doar pe flota proprie, peste prag.</summary>
    public TransportBlock Block(Order order) => new(
        Transport: Transport,
        Label: Label,
        Plate: Trip?.Vehicle.Plate,
        Destination: Trip?.Destination,
        Stop: Stop,
        Stops: Trip?.Stops.Count,
        UitRequired: Transport.Method == Method.Flota && UitRequirement.IsRequired(order));
}
