using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Loturile unui produs dintr-o locație, ca JSON pentru fereastra raftului (harta și 3D):
/// <c>[{ title: "lot L-1 · exp. 12.03.2027", quantity: "40", state: "expired" | "soon" | "" }]</c>.
/// Doar cele cu număr sau dată (marfa fără lot nu are ce arăta).
/// </summary>
public static class LotJson
{
    public static JsonArray Of(IEnumerable<StockLot> lots, DateOnly today) =>
    [
        .. lots.Where(lot => lot.Batch.Length > 0 || lot.Expires is not null).Select(lot => (JsonNode)new JsonObject
        {
            ["title"] = Lots.Title(lot.Batch, lot.Expires),
            ["quantity"] = RomanianFormat.Quantity(lot.Quantity),
            ["state"] = State(lot.Expires, today),
        }),
    ];

    /// <summary>„expired”, „soon” sau gol.</summary>
    public static string State(DateOnly? expires, DateOnly today) =>
        Lots.IsExpired(expires, today) ? "expired" : Lots.IsSoon(expires, today) ? "soon" : "";
}
