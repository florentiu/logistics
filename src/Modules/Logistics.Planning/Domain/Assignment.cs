using Logistics.Orders.Domain;
using Logistics.Settings.Domain.Transport;

namespace Logistics.Planning.Domain;

/// <summary>
/// O comandă cât timp se face planul: regulile o mută dintr-un loc în altul (pe o cursă,
/// neplanificată, cu un cost). Trăiește doar în <see cref="Planner"/>; la sfârșit devine un
/// <see cref="PlannedOrder"/>, care nu se mai schimbă.
/// </summary>
/// <param name="order">Comanda.</param>
/// <param name="km">Distanța pe drum de la depozit.</param>
/// <param name="big">E comandă mare.</param>
/// <param name="manual">Mutată de dispecer.</param>
/// <param name="pinnedVehicle">Mașina aleasă de dispecer.</param>
/// <param name="method">Pe unde pleacă, deocamdată.</param>
/// <param name="carrier">Transportatorul, dacă pleacă prin curierat.</param>
/// <param name="reason">De ce.</param>
public sealed class Assignment(Order order, int km, bool big, bool manual, string? pinnedVehicle, Method method, Carrier? carrier, string reason)
{
    private string? vehicleId;
    private int? stop;
    private double cost;

    public Order Order { get; } = order;

    public int Km { get; } = km;

    public bool Big { get; } = big;

    public bool Manual { get; } = manual;

    public string? PinnedVehicle { get; } = pinnedVehicle;

    public Method Method { get; private set; } = method;

    /// <summary>Transportatorul, dacă pleacă prin curierat.</summary>
    public Carrier? Carrier { get; private set; } = carrier;

    /// <summary>Comandă mică luată de mașină pentru că e pe drum.</summary>
    public bool IsOnTheWay { get; private set; }

    /// <summary>Km în plus pentru ea.</summary>
    public int? Detour { get; private set; }

    public bool Is(Method method) => Method == method;

    public void AssignTo(string vehicleId) => this.vehicleId = vehicleId;

    /// <summary>O comandă mică luată de mașină, pentru că e la <paramref name="detourKm"/> de drumul ei.</summary>
    public void PickUpOnTheWay(double detourKm)
    {
        Method = Method.Flota;
        Carrier = null;
        IsOnTheWay = true;
        Detour = (int)Math.Round(detourKm, MidpointRounding.AwayFromZero);
    }

    public void LeaveUnplanned(string why)
    {
        Method = Method.Neplanificat;
        Carrier = null;
        reason = why;
    }

    public void StopAt(int stop, string why)
    {
        this.stop = stop;
        reason = why;
    }

    public void Charge(double cost) => this.cost = cost;

    /// <summary>Ce s-a hotărât pentru comandă, ca rezultat care nu se mai schimbă.</summary>
    public PlannedOrder Result() => new(
        Order: Order,
        Method: Method,
        Carrier: Carrier,
        Reason: reason,
        Km: Km,
        Big: Big,
        Manual: Manual,
        PinnedVehicle: PinnedVehicle,
        VehicleId: vehicleId,
        Stop: stop,
        OnTheWay: IsOnTheWay,
        Detour: Detour,
        Cost: cost);
}
