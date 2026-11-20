using System.Text.Json.Nodes;
using Tms.Tests.Support;

namespace Tms.Tests.Unit;

/// <summary>Comparația cu fișierele PHP prinde orice diferență, în afară de felul în care PHP scrie numerele și obiectele goale.</summary>
public sealed class GoldenTest
{
    [Theory]
    [InlineData("""{"kg": 207.0, "m3": 1.536}""", """{"kg": 207, "m3": 1.536}""")]
    [InlineData("""{"km": [], "min": []}""", """{"km": {}, "min": {}}""")]
    [InlineData("""[null, true, "București"]""", """[null, true, "București"]""")]
    public void TheSameValuesWrittenDifferentlyAreTheSame(string php, string dotnet) =>
        Assert.Null(Golden.Difference(JsonNode.Parse(php), JsonNode.Parse(dotnet)));

    [Theory]
    [InlineData("""{"a": 1, "b": 2}""", """{"b": 2, "a": 1}""", "$: cheile diferă")]
    [InlineData("""{"a": {"b": 1.5}}""", """{"a": {"b": 1.25}}""", "$[\"a\"][\"b\"]: așteptat 1.5, primit 1.25")]
    [InlineData("""["Brașov"]""", """["Brasov"]""", "$[0]")]
    [InlineData("""[1, 2]""", """[1]""", "$: așteptat 2 elemente, primit 1")]
    [InlineData("""{"x": null}""", """{"x": false}""", "$[\"x\"]")]
    [InlineData("""{"x": []}""", """{"x": {"a": 1}}""", "$[\"x\"]")]
    public void EveryOtherDifferenceIsFoundWithItsPlace(string php, string dotnet, string where) =>
        Assert.StartsWith(where, Golden.Difference(JsonNode.Parse(php), JsonNode.Parse(dotnet)), StringComparison.Ordinal);
}
