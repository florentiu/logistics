using System.Text.Json.Nodes;

namespace Tms.ETransport;

/// <summary>O partidă (livrarea la un client) de pe o cursă: totalurile, dacă e obligatorie, ce lipsește.</summary>
public sealed record Consignment(
    string Id,
    int? Stop,
    string Client,
    string? ClientCui,
    string Address,
    int Lines,
    double GrossKg,
    double ValueLei,
    bool Required,
    IReadOnlyList<string> Missing)
{
    public JsonObject ToJson() => new()
    {
        ["id"] = Id,
        ["stop"] = Stop,
        ["client"] = Client,
        ["clientCui"] = ClientCui,
        ["address"] = Address,
        ["lines"] = Lines,
        ["grossKg"] = GrossKg,
        ["valueLei"] = ValueLei,
        ["required"] = Required,
        ["missing"] = new JsonArray([.. Missing.Select(m => (JsonNode?)m)]),
    };
}
