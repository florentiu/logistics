using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Geo;
using Logistics.Planning;
using Logistics.Shared;
using Logistics.Web.Http;

namespace Logistics.Web.Modules.Planning.Http;

internal static class DayPlanResponse
{
    public static JsonObject From(DayPlan day)
    {
        var plan = day.Plan;
        var depot = plan.Depot;

        return new JsonObject
        {
            ["planDate"] = day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["window"] = new JsonObject { ["from"] = RomanianClock.At(day.From), ["to"] = RomanianClock.At(day.To) },
            ["settings"] = day.Settings.ToJson(),
            ["fleet"] = JsonSerializer.SerializeToNode(day.Fleet.Select(VehicleResponse.From), JsonSerializerOptions.Web),
            ["zones"] = new JsonObject(Locations.Zones.Select(z => KeyValuePair.Create(z.Key, (JsonNode?)z.Value))),
            ["confirmedAt"] = day.ConfirmedAt is { } confirmed ? RomanianClock.Of(confirmed) : null,
            ["movesCount"] = day.MovesCount,
            ["depot"] = new JsonObject { ["name"] = depot.Name, ["lat"] = depot.Point.Lat, ["lng"] = depot.Point.Lng },
            ["orders"] = new JsonArray([.. plan.Orders.Select(o => (JsonNode?)o.ToJson(day.Now))]),
            ["vehicles"] = new JsonArray([.. plan.Trips.Select(t => (JsonNode?)TripToJson(t, day.Now))]),
            ["totals"] = Totals(plan),
            ["byZone"] = ByZone(plan),
            ["distances"] = plan.RealDistances ? "reale" : "estimate",
            ["tomorrow"] = new JsonArray([.. day.Tomorrow.Select(o => (JsonNode?)o.ToJson(day.Now))]),
        };
    }

    private static JsonObject TripToJson(Trip trip, DateTimeOffset now)
    {
        var json = JsonSerializer.SerializeToNode(VehicleResponse.From(trip.Vehicle), JsonSerializerOptions.Web)!.AsObject();
        json["orders"] = new JsonArray([.. trip.Stops.Select(o => (JsonNode?)o.ToJson(now))]);
        json["destination"] = trip.Destination;
        json["m3"] = trip.M3;
        json["capacityM3"] = trip.CapacityM3;
        json["km"] = trip.Km;
        json["minutes"] = trip.Minutes;
        json["cost"] = trip.Cost;
        json["overM3"] = trip.Overloaded;
        json["overKm"] = trip.TooLong;

        return json;
    }

    private static JsonObject Totals(Plan plan)
    {
        var totals = new JsonObject();
        foreach (var lane in plan.Lanes)
        {
            var total = plan.TotalsFor(lane);
            totals[lane] = new JsonObject
            {
                ["count"] = total.Count,
                ["kg"] = total.Kg,
                ["m3"] = total.M3,
                ["parcels"] = total.Parcels,
                ["cost"] = total.Cost,
            };
        }

        return totals;
    }

    private static JsonArray ByZone(Plan plan)
    {
        var rows = new JsonArray();
        foreach (var (id, name) in Locations.Zones)
        {
            var orders = plan.Orders.Where(o => o.Order.Zone == id).ToList();
            var row = new JsonObject { ["id"] = id, ["name"] = name, ["total"] = orders.Count };
            foreach (var lane in plan.Lanes)
            {
                row[lane] = orders.Count(o => o.Lane == lane);
            }
            rows.Add(row);
        }

        return rows;
    }
}
