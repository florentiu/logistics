using System.Globalization;
using System.Text.Json.Nodes;
using Tms.Fleet;
using Tms.Geo;
using Tms.Orders;
using Tms.Settings;

namespace Tms.Planning;

/// <summary>
/// Planul unei zile, cum îl vede dispecerul: comenzile primite până la ora limită, ce a
/// hotărât planificarea (<see cref="Plan"/>), dacă s-a confirmat și ce trece pe mâine.
/// </summary>
/// <param name="Date">Ziua.</param>
/// <param name="From">Începutul ferestrei, inclusiv.</param>
/// <param name="To">Sfârșitul ferestrei, exclusiv.</param>
/// <param name="Settings">Setările cu care s-a calculat.</param>
/// <param name="Fleet">Flota.</param>
/// <param name="Plan">Ce a hotărât planificarea.</param>
/// <param name="Tomorrow">Comenzile intrate după ora limită.</param>
/// <param name="ConfirmedAt">Când s-a confirmat, sau null.</param>
/// <param name="MovesCount">Câte comenzi din plan a mutat dispecerul.</param>
/// <param name="Now">Ora calculului.</param>
public sealed record DayPlan(
    DateOnly Date,
    DateTime From,
    DateTime To,
    CompanySettings Settings,
    IReadOnlyList<Vehicle> Fleet,
    Plan Plan,
    IReadOnlyList<Order> Tomorrow,
    DateTimeOffset? ConfirmedAt,
    int MovesCount,
    DateTimeOffset Now)
{
    public bool IsConfirmed => ConfirmedAt is not null;

    /// <summary>Forma din API (GET /api/plan).</summary>
    public JsonObject ToJson()
    {
        var json = new JsonObject
        {
            ["planDate"] = Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["window"] = new JsonObject { ["from"] = Text(From), ["to"] = Text(To) },
            ["settings"] = Settings.ToJson(),
            ["fleet"] = new JsonArray([.. Fleet.Select(v => (JsonNode?)v.ToJson())]),
            ["zones"] = new JsonObject(Locations.Zones.Select(z => KeyValuePair.Create(z.Key, (JsonNode?)z.Value))),
            ["confirmedAt"] = ConfirmedAt?.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
            ["movesCount"] = MovesCount,
        };
        var plan = Plan.ToJson();
        foreach (var key in plan.Select(p => p.Key).ToList())
        {
            var value = plan[key];
            plan.Remove(key); // un nod are un singur părinte: îl mutăm, nu îl copiem
            json[key] = value;
        }
        json["tomorrow"] = new JsonArray([.. Tomorrow.Select(o => (JsonNode?)o.ToJson(Now))]);

        return json;
    }

    private static string Text(DateTime time) => time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}
