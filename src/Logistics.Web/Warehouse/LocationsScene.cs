using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Ce desenează vederea 3D a locațiilor (<c>Assets/app/locations-3d.js</c>), ca JSON în pagină:
/// <code>
/// {
///   layout:    configurația (forma din Assets/three/warehouse/layout.js),
///   version:   versiunea publicată, sau null: configurația de pornire, din locațiile de acum,
///   locations: { "A-01-1": { blocked: motiv | null, class: id | null, fill: ocuparea (1 = plină) | null, fillText, stock: [{ code, name, quantity, amount, unit, lots: LotJson }] } },
///   outside:   locațiile de raft care nu sunt pe plan,
///   areas:     { receiving: produse în recepție, dispatch: produse la expediere },
///   matches:   codurile găsite de căutare, sau null fără căutare,
///   activity:  { "A-01-1": de câte ori s-a cules de acolo în ultimele ActivityDays zile },
///   picks:     listele de cules, pentru simulare: [{ id, order, client, lines, routed }],
///   pick:      lista simulată (?pick=), sau null: { id, order, client, status, statusTitle, version,
///              routed, lines: [{ index, location, sku, name, quantity, unit }] } (rândurile în
///              ordinea culegerii, PickLines.InOrder; index = poziția din listă)
/// }
/// </code>
/// În <c>locations</c> sunt doar cele ocupate sau blocate: o locație de pe plan care lipsește e
/// liberă. Clasa e a mărfii (după regulile claselor), iar fără marfă de vreo clasă, a rândului
/// (sau a nivelului). Cantitățile vin scrise ca pentru oameni, ca în harta rafturilor.
/// </summary>
public static class LocationsScene
{
    /// <summary>Activitatea (culegerile) se numără pe atâtea zile în urmă.</summary>
    public const int ActivityDays = 30;

    public static string Json(
        WarehouseLayout layout,
        int? version,
        IReadOnlyList<Location> locations,
        IReadOnlyList<StockItem> stock,
        IReadOnlyList<Location>? matches,
        IReadOnlyDictionary<string, int>? activity = null,
        IReadOnlyDictionary<string, LocationFill>? fills = null,
        ILookup<string, StockLot>? lots = null,
        DateOnly today = default,
        PickSimulation? picking = null)
    {
        var byLocation = stock.ToLookup(item => item.Location, StringComparer.Ordinal);
        var rows = layout.Racks.ToDictionary(rack => rack.Row, StringComparer.Ordinal);
        var onPlan = LayoutLocations.Of(layout).Select(location => location.Code).ToHashSet(StringComparer.Ordinal);

        var entries = new JsonObject();
        foreach (var location in locations.Where(location => location.IsRack))
        {
            var items = byLocation[location.Code].ToList();
            if (items.Count == 0 && !location.IsBlocked)
            {
                continue;
            }
            var productClass = items.Select(item => layout.StorageClasses.FirstOrDefault(c => c.Matches(item.ProductCode))).FirstOrDefault(c => c is not null);
            var rowClass = rows.TryGetValue(location.Row, out var rack) ? rack.ClassOf(location.Level) : null;
            var fill = fills?.GetValueOrDefault(location.Code);
            entries[location.Code] = new JsonObject
            {
                ["blocked"] = location.BlockedReason,
                ["class"] = productClass?.Id ?? rowClass,
                ["fill"] = fill?.Ratio is { } ratio ? Math.Round(ratio, 3) : null,
                ["fillText"] = fill?.Describe(),
                ["stock"] = new JsonArray([.. items.Select(item => (JsonNode)new JsonObject
                {
                    ["code"] = item.ProductCode,
                    ["name"] = item.ProductName,
                    ["quantity"] = RomanianFormat.Quantity(item.Quantity),
                    ["amount"] = Quantities.Normalized(item.Quantity),
                    ["unit"] = item.Unit,
                    ["lots"] = LotJson.Of(lots?[location.Code].Where(lot => lot.ProductCode == item.ProductCode) ?? [], today),
                })]),
            };
        }

        var scene = new JsonObject
        {
            ["layout"] = JsonSerializer.SerializeToNode(layout, DocumentJson.Options),
            ["version"] = version,
            ["locations"] = entries,
            ["outside"] = new JsonArray([.. locations.Where(l => l.IsRack && !onPlan.Contains(l.Code)).Select(l => (JsonNode)l.Code)]),
            ["areas"] = new JsonObject
            {
                ["receiving"] = byLocation[Location.ReceivingCode].Count(),
                ["dispatch"] = byLocation[Location.DispatchCode].Count(),
            },
            ["matches"] = matches is null ? null : new JsonArray([.. matches.Select(l => (JsonNode)l.Code)]),
            ["activity"] = new JsonObject((activity ?? new Dictionary<string, int>()).OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => KeyValuePair.Create(pair.Key, (JsonNode?)pair.Value))),
            ["activityDays"] = ActivityDays,
            ["picks"] = new JsonArray([.. (picking?.Open ?? []).Select(pick => (JsonNode)new JsonObject
            {
                ["id"] = pick.Id,
                ["order"] = pick.OrderNumber,
                ["client"] = pick.Client,
                ["lines"] = pick.Lines.Count,
                ["routed"] = pick.Routed,
            })]),
            ["pick"] = picking?.Selected is { } selected ? PickJson(selected, picking.Plan) : null,
        };

        // codificatorul implicit scrie „<” ca secvență Unicode: textul nu poate închide elementul script
        return scene.ToJsonString();
    }

    private static JsonObject PickJson(Pick pick, LayoutPlan plan) => new()
    {
        ["id"] = pick.Id,
        ["order"] = pick.OrderNumber,
        ["client"] = pick.Client,
        ["status"] = pick.Status.Value,
        ["statusTitle"] = pick.Status.Title,
        ["version"] = pick.Version,
        ["routed"] = pick.Routed,
        ["lines"] = new JsonArray([.. PickLines.InOrder(pick, plan).Select(entry => (JsonNode)new JsonObject
        {
            ["index"] = entry.Index,
            ["location"] = entry.Line.Location,
            ["sku"] = entry.Line.Sku,
            ["name"] = entry.Line.Name,
            ["quantity"] = RomanianFormat.Quantity(entry.Line.Quantity),
            ["unit"] = entry.Line.Unit,
        })]),
    };
}

/// <summary>Simularea culegerii în Locații 3D: listele de cules, cea aleasă (sau niciuna) și planul (ordinea rândurilor).</summary>
/// <param name="Open">Listele de cules, din care se alege.</param>
/// <param name="Selected">Lista simulată (<c>?pick=</c>), de cules sau nu; null: niciuna.</param>
/// <param name="Plan">Planul depozitului: ordinea rândurilor pe drumul prin culoare.</param>
public sealed record PickSimulation(IReadOnlyList<Pick> Open, Pick? Selected, LayoutPlan Plan);
