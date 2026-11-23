using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

namespace Logistics.Settings.Domain.Transport;

/// <summary>
/// Ce știm despre transportul unei comenzi:
/// <list type="bullet">
/// <item>pleacă cu flota, printr-un transportator sau e neplanificată (din planul de azi sau
/// dintr-un plan confirmat);</item>
/// <item>a intrat după ora limită, deci intră în planul de mâine;</item>
/// <item>nu știm (planul zilei ei nu a fost confirmat).</item>
/// </list>
/// </summary>
public sealed record OrderTransport
{
    /// <summary>Cheia pentru „mâine” în API și în filtrul paginii Comenzi.</summary>
    public const string TomorrowKey = "maine";

    private OrderTransport(Method? method, Carrier? carrier, bool isTomorrow, string reason)
    {
        Method = method;
        Carrier = carrier;
        IsTomorrow = isTomorrow;
        Reason = reason;
    }

    public Method? Method { get; }

    public Carrier? Carrier { get; }

    public bool IsTomorrow { get; }

    public string Reason { get; }

    /// <summary>Cu flota sau neplanificată (pentru curierat: <see cref="ByCarrier"/>).</summary>
    public static OrderTransport By(Method method, string reason) => new(method, null, false, reason);

    public static OrderTransport ByCarrier(Carrier carrier, string reason) =>
        new(Transport.Method.Curierat, carrier, false, reason);

    /// <param name="cutoff">Ora limită (HH:MM).</param>
    public static OrderTransport Tomorrow(string cutoff) => new(null, null, true, $"Intrată după {cutoff} → planul de mâine");

    public static OrderTransport Unknown() => new(null, null, false, "Planul zilei nu a fost confirmat");

    public bool IsKnown => Method is not null || IsTomorrow;

    /// <summary>Cheia din API, din filtru și de pe foaie: „flota”, transportatorul, „maine” sau null dacă nu știm.</summary>
    public string? Key => IsTomorrow ? TomorrowKey : Carrier?.Id ?? Method?.Value;

    /// <summary>Cum se numește, pentru oameni („Mașina proprie”, numele transportatorului).</summary>
    public string Label => Carrier?.Name ?? Method?.Label ?? "—";

    /// <summary>Tokenul culorii din temă: „flota”, „neplanificat” sau al transportatorului („carrier-2”).</summary>
    public string? ColorToken => Carrier?.ColorToken ?? Method?.Value;

    public JsonObject ToJson() => new() { ["method"] = Key, ["reason"] = Reason };

    /// <summary>Filtrul din pagina Comenzi: cheie → titlu.</summary>
    public static ReadOnlyDictionary<string, string> Filters(Carriers carriers)
    {
        var filters = new OrderedDictionary<string, string>
        {
            [Transport.Method.Neplanificat.Value] = Transport.Method.Neplanificat.Title,
            [Transport.Method.Flota.Value] = Transport.Method.Flota.Title,
        };
        foreach (var carrier in carriers.All)
        {
            filters[carrier.Id] = carrier.Name;
        }
        filters.TryAdd(TomorrowKey, "Pentru mâine"); // un transportator cu cheia „maine” rămâne cum e

        return new ReadOnlyDictionary<string, string>(filters);
    }
}
