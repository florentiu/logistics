using System.Globalization;
using System.Text.Json.Nodes;
using Tms.Shared;

namespace Tms.Settings;

/// <summary>
/// Setările firmei: programul zilei, depozitul, regulile planificării și firma. Se citesc
/// peste valorile implicite (<see cref="DefaultValues"/>), care dau și forma din API.
/// </summary>
/// <remarks>În PHP se numea Settings, ca namespace-ul; în C# numele ar fi fost al namespace-ului.</remarks>
/// <param name="Cutoff">HH:MM, ora limită pentru comenzile zilei.</param>
/// <param name="PlanningEnd">HH:MM, până când se confirmă planul.</param>
/// <param name="Depot">Depozitul.</param>
/// <param name="Rules">Pragurile și transportatorii.</param>
/// <param name="Company">Firma.</param>
public sealed record CompanySettings(string Cutoff, string PlanningEnd, Depot Depot, PlanningRules Rules, Company Company)
{
    /// <summary>Valorile implicite, în forma din API și din bază (o copie nouă la fiecare apel).</summary>
    public static JsonObject DefaultValues() => new()
    {
        ["cutoff"] = "16:00",              // până la ora asta se primesc comenzile pentru planul zilei
        ["planningEnd"] = "19:00",         // până la ora asta trebuie confirmat planul
        ["depot"] = Depot.DefaultCity,
        ["bigParcels"] = 8,                // comandă mare de la ... cutii
        ["bigM3"] = 0.6,                   // ... sau de la ... m³ (sau dacă are palet)
        ["maxRouteKm"] = 800,              // cursa unei mașini pe zi (dus-întors) nu trece automat de atât
        ["maxDetourKm"] = 15,              // coletele mici la cel mult atâția km de drumul mașinii merg cu ea
        ["maxDetourBigKm"] = 60,           // comenzile mari intră pe o cursă pornită doar cu ocol de cel mult atât
        ["costPerKm"] = 2.5,
        // Transportatorii firmei (cel puțin unul): pe unde pleacă ce nu duce flota.
        // Cheile (id) sunt cele din plan și din datele salvate; numele se pot schimba.
        ["carriers"] = new JsonArray(
            new JsonObject { ["id"] = "platforma", ["name"] = "Platformă curierat", ["perParcel"] = 18, ["integration"] = "manual", ["color"] = 1 },
            new JsonObject { ["id"] = "curier", ["name"] = "Curier", ["perParcel"] = 16, ["integration"] = "manual", ["color"] = 2 }),
        // Firma care declară în RO e-Transport și adresa depozitului (locul de plecare)
        ["company"] = new Company().ToJson(),
        ["smallByZone"] = new JsonObject
        {
            ["bucuresti-ilfov"] = "curier",
            ["muntenia"] = "platforma",
            ["oltenia"] = "platforma",
            ["dobrogea"] = "curier",
            ["moldova"] = "platforma",
            ["transilvania"] = "platforma",
            ["banat"] = "curier",
            ["crisana-maramures"] = "curier",
        },
    };

    public static CompanySettings Defaults() => FromArray([]);

    /// <summary>
    /// Setările salvate, peste valorile implicite. Cheile necunoscute (de exemplu din versiuni
    /// vechi) se ignoră.
    /// </summary>
    public static CompanySettings FromArray(JsonObject saved)
    {
        var settings = DefaultValues();
        MergeInto(settings, saved, skip: ["carriers", "rates"]); // o listă: nu se amestecă cu cea implicită
        settings["carriers"] = CarriersFrom(saved);

        return new CompanySettings(
            Cutoff: settings["cutoff"].ReadString(),
            PlanningEnd: settings["planningEnd"].ReadString(),
            Depot: Depot.Locate(settings["depot"].ReadString()),
            Rules: PlanningRules.FromSettings(settings),
            Company: Company.FromArray(settings["company"] as JsonObject ?? []));
    }

    /// <summary>[început, sfârșit) pentru planul zilei: de ieri la ora limită până în ziua aceea la ora limită.</summary>
    public (DateTime From, DateTime To) WindowFor(DateOnly day)
    {
        var parts = Cutoff.Split(':');
        int Part(int i) => i < parts.Length && int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        var to = day.ToDateTime(TimeOnly.MinValue).AddHours(Part(0)).AddMinutes(Part(1));

        return (to.AddDays(-1), to);
    }

    public CompanySettings WithCompany(Company company) => this with { Company = company };

    /// <summary>Forma din API și din baza de date: cheile din <see cref="DefaultValues"/>, în aceeași ordine.</summary>
    public JsonObject ToJson() => new()
    {
        ["cutoff"] = Cutoff,
        ["planningEnd"] = PlanningEnd,
        ["depot"] = Depot.Name,
        ["bigParcels"] = Rules.BigParcels,
        ["bigM3"] = Rules.BigM3,
        ["maxRouteKm"] = Rules.MaxRouteKm,
        ["maxDetourKm"] = Rules.MaxDetourKm,
        ["maxDetourBigKm"] = Rules.MaxDetourBigKm,
        ["costPerKm"] = Rules.CostPerKm,
        ["carriers"] = Rules.Carriers.ToJson(),
        ["company"] = Company.ToJson(),
        ["smallByZone"] = new JsonObject(Rules.SmallByZone.Select(z => KeyValuePair.Create(z.Key, (JsonNode?)z.Value))),
    };

    /// <summary>
    /// Valorile salvate peste cele implicite: două obiecte se combină cheie cu cheie, iar
    /// altceva înlocuiește valoarea implicită. O listă goală (cum scrie PHP un obiect gol) nu
    /// schimbă nimic. Ce se pune e o copie: un nod JSON are un singur părinte.
    /// </summary>
    private static void MergeInto(JsonObject into, JsonObject from, string[]? skip = null)
    {
        foreach (var (key, value) in from)
        {
            if (skip?.Contains(key) == true)
            {
                continue;
            }
            switch (into[key], value)
            {
                case (JsonObject child, JsonObject saved):
                    MergeInto(child, saved);
                    break;
                case (JsonObject, JsonArray { Count: 0 }):
                    break;
                default:
                    into[key] = value?.DeepClone();
                    break;
            }
        }
    }

    /// <summary>
    /// Transportatorii salvați. Setările dinainte de transportatori aveau doar tarifele
    /// („rates”) pentru platformă și curier: devin cei doi transportatori impliciți.
    /// </summary>
    private static JsonArray CarriersFrom(JsonObject saved)
    {
        var list = saved["carriers"] switch
        {
            JsonArray array => array.ToList(),
            JsonObject map => map.Select(c => c.Value).ToList(),
            _ => [],
        };
        if (list.Count > 0)
        {
            return [.. list.OfType<JsonObject>().Where(c => c["id"] is not null && c["name"] is not null).Select(c => c.DeepClone())];
        }

        var carriers = DefaultValues()["carriers"]!.DeepClone().AsArray();
        foreach (var carrier in carriers.OfType<JsonObject>())
        {
            var rate = ((saved["rates"] as JsonObject)?[carrier["id"].ReadString()] as JsonObject)?["perParcel"];
            if (rate.IsNumber)
            {
                carrier["perParcel"] = rate!.DeepClone();
            }
        }

        return carriers;
    }
}
