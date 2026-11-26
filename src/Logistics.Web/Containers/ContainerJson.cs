using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.Containers;
using Logistics.Domain.Geo;

namespace Logistics.Web.Containers;

/// <summary>Containerele ca JSON, pentru <see cref="ContainersApiController"/>: orele cu decalajul zilei (ora României), stările în camelCase.</summary>
public static class ContainerJson
{
    /// <summary>Containerul și drumul lui; cu <paramref name="events"/>, și evenimentele.</summary>
    public static JsonObject Container(ContainerView view, bool events = false)
    {
        var container = view.Container;
        var json = new JsonObject
        {
            ["number"] = view.Number,
            ["active"] = container.Active,
            ["source"] = container.Source,
            ["line"] = container.Line is { } line ? new JsonObject { ["code"] = line.Code, ["name"] = line.Name } : null,
            ["origin"] = Port(container.Origin),
            ["destination"] = Port(container.Destination),
            ["eta"] = Moment(container.Eta),
            ["ata"] = Moment(container.Ata),
            ["etaPassed"] = view.Journey.EtaPassed,
            ["status"] = Camel(view.Journey.Status.ToString()),
            ["text"] = view.Journey.Text,
            ["vessel"] = Vessel(view.Journey.Vessel),
            ["checkedAt"] = Moment(container.CheckedAt),
            ["lastResult"] = container.LastResult is { } result ? Camel(result.ToString()) : null,
            ["problem"] = container.Problem,
        };
        if (events)
        {
            json["events"] = new JsonArray([.. view.Events.Select(item => (JsonNode)new JsonObject
            {
                ["at"] = Moment(item.At),
                ["kind"] = Camel(item.Kind.ToString()),
                ["actual"] = item.Actual,
                ["port"] = Port(item.Port),
                ["vessel"] = Vessel(item.Vessel),
                ["voyage"] = item.Voyage,
                ["description"] = item.Description,
            })]);
        }

        return json;
    }

    /// <summary>O sursă: cheia, numele, locul în ordine (null: nefolosită), limita lunară, dacă are cheie (niciodată cheia) și câte a luat luna asta.</summary>
    public static JsonObject Source(SourceState state) => new()
    {
        ["source"] = state.Source.Key,
        ["name"] = state.Source.Name,
        ["position"] = state.Position,
        ["monthlyLimit"] = state.MonthlyLimit,
        ["hasKey"] = state.HasKey,
        ["takenThisMonth"] = state.TakenThisMonth,
    };

    /// <summary>
    /// Harta containerelor urmărite care n-au ieșit din port, ca GeoJSON (coordonatele [lng, lat]):
    /// pentru fiecare, drumul parcurs și cel rămas pe mare (<c>kind</c> „traveled”, „remaining”) și
    /// unde e acum („container”: starea, nava, drumul, ETA-ul și dacă locul e estimat pe mare), apoi
    /// porturile drumurilor („port”, cu destinațiile marcate).
    /// </summary>
    public static JsonObject Map(IEnumerable<ContainerView> views, ISeaRoutes routes, DateTimeOffset now)
    {
        List<JsonNode> features = [];
        var ports = new OrderedDictionary<string, (Port Port, bool Destination)>();
        foreach (var view in views.Where(view => view.Container is { Active: true, DeliveredAt: null }))
        {
            var trace = ContainerTrace.Of(view.Container, view.Journey, routes, now);
            if (trace.Position is not { } position)
            {
                continue;
            }
            foreach (var (line, kind) in new[] { (trace.Traveled, "traveled"), (trace.Remaining, "remaining") }.Where(pair => pair.Item1.Count > 1))
            {
                features.Add(Feature(
                    new JsonObject { ["type"] = "LineString", ["coordinates"] = new JsonArray([.. line.Select(Coordinates)]) },
                    new JsonObject { ["kind"] = kind, ["number"] = view.Number }));
            }
            var container = view.Container;
            features.Add(Feature(
                new JsonObject { ["type"] = "Point", ["coordinates"] = Coordinates(position) },
                new JsonObject
                {
                    ["kind"] = "container",
                    ["number"] = view.Number,
                    ["status"] = Camel(view.Journey.Status.ToString()),
                    ["statusTitle"] = view.StatusTitle,
                    ["tone"] = view.Tone,
                    ["text"] = view.Journey.Text,
                    ["vessel"] = view.Journey.Vessel?.Name,
                    ["origin"] = container.Origin?.Name,
                    ["destination"] = container.Destination?.Name,
                    ["eta"] = Moment(container.Eta),
                    ["etaPassed"] = view.Journey.EtaPassed,
                    ["atSea"] = trace.AtSea,
                }));
            foreach (var port in trace.Places)
            {
                var key = port.Code.Length > 0 ? port.Code : port.Name;
                var destination = port.IsSameAs(container.Destination) || (ports.TryGetValue(key, out var seen) && seen.Destination);
                ports[key] = (port, destination);
            }
        }
        features.AddRange(ports.Values.Select(place => Feature(
            new JsonObject { ["type"] = "Point", ["coordinates"] = Coordinates(place.Port.Location!) },
            new JsonObject { ["kind"] = "port", ["code"] = place.Port.Code, ["name"] = place.Port.Name, ["destination"] = place.Destination })));

        return new JsonObject { ["type"] = "FeatureCollection", ["features"] = new JsonArray([.. features]) };
    }

    private static JsonObject Feature(JsonObject geometry, JsonObject properties) =>
        new() { ["type"] = "Feature", ["geometry"] = geometry, ["properties"] = properties };

    private static JsonArray Coordinates(Point point) => [point.Lng, point.Lat];

    private static JsonObject? Port(Port? port) =>
        port is null ? null : new JsonObject { ["code"] = port.Code, ["name"] = port.Name, ["location"] = port.Location?.ToJson() };

    private static JsonObject? Vessel(Vessel? vessel) => vessel is null ? null : new JsonObject { ["name"] = vessel.Name, ["imo"] = vessel.Imo };

    private static string? Moment(DateTimeOffset? at) => at?.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
