using System.Text.Json.Nodes;

namespace Logistics.Tests.Support;

/// <summary>Două JSON-uri cu aceleași valori (<see cref="JsonNode.DeepEquals"/>: numerele după valoare, cheile în orice ordine).</summary>
public static class JsonAssert
{
    public static void Equal(JsonNode? expected, JsonNode? actual)
    {
        if (!JsonNode.DeepEquals(expected, actual))
        {
            Assert.Fail($"JSON-ul diferă.\n  așteptat: {expected?.ToJsonString() ?? "null"}\n  primit:   {actual?.ToJsonString() ?? "null"}");
        }
    }

    public static void Equal(string expected, JsonNode? actual) => Equal(JsonNode.Parse(expected), actual);
}
