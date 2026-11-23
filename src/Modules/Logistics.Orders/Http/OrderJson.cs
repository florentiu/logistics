using System.Text.Json.Nodes;
using Logistics.Orders.Domain;

namespace Logistics.Orders.Http;

/// <summary>Forma unei comenzi în <c>/api/orders</c>.</summary>
public static class OrderJson
{
    /// <summary>Pachetele ca listă, numerele ca numere, ora ca text.</summary>
    public static JsonObject Present(OrderRecord order) => new()
    {
        ["number"] = order.Number,
        ["received_at"] = order.ReceivedAt,
        ["client"] = order.Client,
        ["city"] = order.City,
        ["county"] = order.County,
        ["zone"] = order.Zone,
        ["lat"] = order.Lat,
        ["lng"] = order.Lng,
        ["parcels"] = order.Parcels,
        ["weight_kg"] = order.WeightKg,
        ["volume_m3"] = order.VolumeM3,
        ["packages"] = JsonNode.Parse(order.Packages),
    };
}
