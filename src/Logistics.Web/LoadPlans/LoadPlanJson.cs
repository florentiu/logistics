using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.LoadPlans;
using Logistics.Domain.Shared;

namespace Logistics.Web.LoadPlans;

/// <summary>
/// Simulările ca JSON, pentru API (<see cref="LoadPlansApiController"/>): documentul (forma lui
/// <see cref="LoadPlan"/>, cheile camelCase) și spațiile standard, cu valorile lor de pornire.
/// </summary>
public static class LoadPlanJson
{
    public static JsonNode? Plan(LoadPlan plan) => JsonSerializer.SerializeToNode(plan, DocumentJson.Options);

    public static JsonNode? Spaces() => JsonSerializer.SerializeToNode(CargoSpaces.All, DocumentJson.Options);

    /// <summary>Ce primește editorul: simularea și spațiile standard.</summary>
    public static JsonObject Editor(LoadPlan plan) => new() { ["plan"] = Plan(plan), ["spaces"] = Spaces() };
}
