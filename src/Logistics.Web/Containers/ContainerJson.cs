using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.Containers;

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

    private static JsonObject? Port(Port? port) => port is null ? null : new JsonObject { ["code"] = port.Code, ["name"] = port.Name };

    private static JsonObject? Vessel(Vessel? vessel) => vessel is null ? null : new JsonObject { ["name"] = vessel.Name, ["imo"] = vessel.Imo };

    private static string? Moment(DateTimeOffset? at) => at?.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
