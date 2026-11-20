using System.Text.Json.Nodes;

namespace Tms.Tests.Support;

/// <summary>Două JSON-uri la fel, după regulile din <see cref="Golden"/> (chei în ordine, numere după valoare).</summary>
public static class JsonAssert
{
    public static void Equal(JsonNode? expected, JsonNode? actual)
    {
        if (Golden.Difference(expected, actual) is { } difference)
        {
            Assert.Fail($"JSON-ul diferă la {difference}");
        }
    }

    public static void Equal(string expected, JsonNode? actual) => Equal(JsonNode.Parse(expected), actual);
}
