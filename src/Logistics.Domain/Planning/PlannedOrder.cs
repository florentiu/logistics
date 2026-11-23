using System.Text.Json.Nodes;
using Logistics.Domain.Orders;
using Logistics.Domain.Settings.Transport;

namespace Logistics.Domain.Planning;

/// <summary>
/// O comandă în planul zilei, gata hotărâtă: pe unde pleacă și de ce, iar pentru flotă pe ce
/// mașină și la a câta oprire, pentru curierat prin ce transportator. Nu se mai schimbă (o
/// face <see cref="Assignment.Result"/>).
/// </summary>
/// <param name="Order">Comanda.</param>
/// <param name="Method">Pe unde pleacă.</param>
/// <param name="Carrier">Transportatorul, la curierat.</param>
/// <param name="Reason">De ce.</param>
/// <param name="Km">Distanța pe drum de la depozit.</param>
/// <param name="Big">E comandă mare.</param>
/// <param name="Manual">Mutată de dispecer.</param>
/// <param name="PinnedVehicle">Mașina aleasă de dispecer.</param>
/// <param name="VehicleId">Mașina, la flotă.</param>
/// <param name="Stop">A câta oprire e pe cursă (null dacă nu pleacă cu flota).</param>
/// <param name="OnTheWay">Comandă mică luată de mașină pentru că e pe drum.</param>
/// <param name="Detour">Km în plus pentru ea.</param>
/// <param name="Cost">Lei, la transportatori (flota are costul pe cursă).</param>
public sealed record PlannedOrder(
    Order Order,
    Method Method,
    Carrier? Carrier,
    string Reason,
    int Km,
    bool Big,
    bool Manual,
    string? PinnedVehicle,
    string? VehicleId,
    int? Stop,
    bool OnTheWay,
    int? Detour,
    double Cost)
{
    public bool Is(Method method) => Method == method;

    /// <summary>Coloana din plan: „neplanificat”, „flota” sau cheia transportatorului.</summary>
    public string Lane => Carrier?.Id ?? Method.Value;

    public OrderTransport Transport() =>
        Carrier is not null ? OrderTransport.ByCarrier(Carrier, Reason) : OrderTransport.By(Method, Reason);

    /// <summary>Forma din JSON-ul planului: comanda, plus ce a hotărât planificarea.</summary>
    public JsonObject ToJson(DateTimeOffset now)
    {
        var json = Order.ToJson(now);
        json["km"] = Km;
        json["big"] = Big;
        json["manual"] = Manual;
        json["vehicleId"] = VehicleId;
        json["pinnedVehicle"] = PinnedVehicle;
        json["stop"] = Stop;
        json["onTheWay"] = OnTheWay;
        json["detour"] = Detour;
        json["cost"] = Cost;
        json["method"] = Lane;
        json["reason"] = Reason;

        return json;
    }
}
