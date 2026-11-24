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
///   locations: { "A-01-1": { blocked: motiv | null, class: id | null, stock: [{ code, name, quantity, unit }] } },
///   outside:   locațiile de raft care nu sunt pe plan,
///   areas:     { receiving: produse în recepție, dispatch: produse la expediere },
///   matches:   codurile găsite de căutare, sau null fără căutare
/// }
/// </code>
/// În <c>locations</c> sunt doar cele ocupate sau blocate: o locație de pe plan care lipsește e
/// liberă. Clasa e a mărfii (după regulile claselor), iar fără marfă de vreo clasă, a rândului
/// (sau a nivelului). Cantitățile vin scrise ca pentru oameni, ca în harta rafturilor.
/// </summary>
public static class LocationsScene
{
    public static string Json(
        WarehouseLayout layout,
        int? version,
        IReadOnlyList<Location> locations,
        IReadOnlyList<StockItem> stock,
        IReadOnlyList<Location>? matches)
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
            entries[location.Code] = new JsonObject
            {
                ["blocked"] = location.BlockedReason,
                ["class"] = productClass?.Id ?? rowClass,
                ["stock"] = new JsonArray([.. items.Select(item => (JsonNode)new JsonObject
                {
                    ["code"] = item.ProductCode,
                    ["name"] = item.ProductName,
                    ["quantity"] = RomanianFormat.Quantity(item.Quantity),
                    ["unit"] = item.Unit,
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
        };

        // codificatorul implicit scrie „<” ca secvență Unicode: textul nu poate închide elementul script
        return scene.ToJsonString();
    }
}
