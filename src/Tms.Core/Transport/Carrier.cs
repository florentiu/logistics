using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tms.Shared;

namespace Tms.Transport;

/// <summary>
/// Un transportator prin care pleacă coletele (o platformă de curierat, un curier), ales de
/// firmă în Setări. Cheia lui (<see cref="Id"/>) e cea din plan, din mutări și din planurile
/// confirmate („platforma”); de aceea nu se schimbă când se schimbă numele.
/// </summary>
public sealed partial record Carrier
{
    /// <summary>Cum se generează AWB-ul: de mână sau printr-o integrare (API) a transportatorului.</summary>
    public static IReadOnlyDictionary<string, string> Integrations { get; } = new ReadOnlyDictionary<string, string>(
        new OrderedDictionary<string, string>
        {
            ["manual"] = "Manual (AWB scris de mână)",
            ["innoship"] = "Innoship (API)",
        });

    /// <summary>Câte culori de transportator are fiecare temă (--tms-carrier-1 … 6).</summary>
    public const int Colors = 6;

    /// <param name="id">Cheia.</param>
    /// <param name="name">Numele, pentru oameni.</param>
    /// <param name="perParcel">Lei pe colet, pentru costul estimat (double, ca toate costurile din plan).</param>
    /// <param name="integration">O cheie din <see cref="Integrations"/>.</param>
    /// <param name="color">Culoarea din temă (1 … <see cref="Colors"/>).</param>
    /// <param name="options">
    /// Ce cere integrarea, fără secrete (la Innoship: location, courierId, serviceId). Cheia
    /// API stă criptată, separat (<see cref="ISecrets"/>).
    /// </param>
    public Carrier(
        string id,
        string name,
        double perParcel,
        string integration = "manual",
        int color = 1,
        IReadOnlyDictionary<string, CarrierOption>? options = null)
    {
        Id = id;
        Name = name;
        PerParcel = perParcel;
        Integration = integration;
        Color = color;
        Options = options ?? ReadOnlyDictionary<string, CarrierOption>.Empty;
    }

    public string Id { get; }

    public string Name { get; }

    public double PerParcel { get; }

    public string Integration { get; }

    public int Color { get; }

    public IReadOnlyDictionary<string, CarrierOption> Options { get; }

    /// <summary>Tokenul culorii lui din temă („carrier-2”).</summary>
    public string ColorToken => $"carrier-{Color}";

    /// <summary>Numele cheii API a transportatorului în <see cref="ISecrets"/>.</summary>
    public string SecretKey => $"carrier.{Id}.apiKey";

    /// <summary>O cheie bună: litere mici, cifre și liniuță, cel mult 30, și nu a unei metode („flota”).</summary>
    public static bool IsValidId(string id) => ValidId().IsMatch(id) && Method.TryFrom(id) is null;

    /// <summary>Un transportator care nu mai e în Setări (șters între timp): îl arătăm după cheie.</summary>
    public static Carrier Unknown(string id) => new(id, id, 0);

    /// <summary>Din setările salvate sau din formular; ce lipsește sau nu se poate citi ia valoarea implicită.</summary>
    public static Carrier FromArray(JsonObject row)
    {
        var integration = row["integration"].ReadString();
        var color = row["color"].ReadInt32(fallback: 1);

        return new Carrier(
            id: row["id"].ReadString(),
            name: row["name"].ReadString(),
            perParcel: row["perParcel"].ReadDouble(),
            integration: Integrations.ContainsKey(integration) ? integration : "manual",
            color: color is >= 1 and <= Colors ? color : 1,
            options: row["options"] is JsonObject options ? ReadOptions(options) : null);
    }

    public JsonObject ToJson()
    {
        var json = new JsonObject
        {
            ["id"] = Id,
            ["name"] = Name,
            ["perParcel"] = PerParcel,
            ["integration"] = Integration,
            ["color"] = Color,
        };
        if (Options.Count > 0) // fără opțiuni, forma de dinainte
        {
            json["options"] = new JsonObject(Options.Select(o => KeyValuePair.Create(o.Key, (JsonNode?)o.Value.ToJson())));
        }

        return json;
    }

    /// <summary>La fel dacă au aceleași câmpuri și aceleași opțiuni (nu doar aceeași listă de opțiuni).</summary>
    public bool Equals(Carrier? other) =>
        other is not null
        && (Id, Name, PerParcel, Integration, Color) == (other.Id, other.Name, other.PerParcel, other.Integration, other.Color)
        && Options.Count == other.Options.Count
        && Options.All(o => other.Options.TryGetValue(o.Key, out var value) && value == o.Value);

    public override int GetHashCode() => HashCode.Combine(Id, Name, PerParcel, Integration, Color, Options.Count);

    /// <summary>Doar numerele întregi și textele; restul (liste, obiecte, zecimale) se lasă deoparte.</summary>
    private static ReadOnlyDictionary<string, CarrierOption> ReadOptions(JsonObject options)
    {
        var read = new OrderedDictionary<string, CarrierOption>();
        foreach (var (key, value) in options)
        {
            if (value is JsonValue text && text.TryGetValue(out string? s))
            {
                read[key] = s;
            }
            else if (value.IsNumber
                && int.TryParse(value!.ToJsonString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
            {
                read[key] = number;
            }
        }

        return new ReadOnlyDictionary<string, CarrierOption>(read);
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,29}$")]
    private static partial Regex ValidId();
}
