using System.Text.Json.Nodes;

namespace Tms.Transport;

/// <summary>
/// Transportatorii firmei, în ordinea din Setări (cel puțin unul). Tot de aici vin cheile
/// coloanelor din plan: neplanificat, flota, apoi fiecare transportator.
/// </summary>
public sealed class Carriers
{
    public Carriers(IEnumerable<Carrier> carriers)
    {
        All = [.. carriers];
        if (All.Count == 0)
        {
            throw new ArgumentException("Firma are nevoie de cel puțin un transportator.", nameof(carriers));
        }
    }

    /// <summary>În ordinea din Setări.</summary>
    public IReadOnlyList<Carrier> All { get; }

    public Carrier First => All[0];

    public IReadOnlyList<string> Ids => [.. All.Select(c => c.Id)];

    /// <summary>Cheile coloanelor din plan, în ordine: neplanificat, flota, apoi transportatorii.</summary>
    public IReadOnlyList<string> Lanes => [Method.Neplanificat.Value, Method.Flota.Value, .. Ids];

    public static Carriers FromArray(JsonArray rows) => new(rows.OfType<JsonObject>().Select(Carrier.FromArray));

    public Carrier? Find(string id) => All.FirstOrDefault(c => c.Id == id);

    /// <summary>Transportatorul cu cheia dată; unul șters se arată după cheie.</summary>
    public Carrier Get(string id) => Find(id) ?? Carrier.Unknown(id);

    /// <summary>Transportul după cheia salvată („flota”, „platforma” …).</summary>
    public OrderTransport Transport(string lane, string reason) => Method.TryFrom(lane) switch
    {
        Method method when method != Method.Curierat => OrderTransport.By(method, reason),
        _ => OrderTransport.ByCarrier(Get(lane), reason),
    };

    /// <summary>E o cheie care se poate citi: o metodă sau un transportator (chiar și șters).</summary>
    public static bool IsLane(string lane) =>
        lane == Method.Neplanificat.Value || lane == Method.Flota.Value || Carrier.IsValidId(lane);

    public JsonArray ToJson() => [.. All.Select(c => c.ToJson())];
}
