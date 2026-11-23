using Logistics.Web.Search;

namespace Logistics.Web.Tests.Unit;

/// <summary>
/// Căutarea aplicației (Ctrl K) peste toate sursele: textul curățat, grupurile cu un cod
/// care începe cu textul căutat întâi, cel mult <see cref="AppSearch.Limit"/> pe sursă.
/// </summary>
public sealed class AppSearchTest
{
    [Fact]
    public async Task GroupsWhereACodeStartsWithTheTextComeFirst()
    {
        var search = new AppSearch([new Clients(), new Plates()]);

        var groups = await search.FindAsync("  b   01-log ");

        Assert.Equal(["Vehicule", "Clienți"], groups.Select(g => g.Title)); // „B 01 LOG” începe cu „b01log”
        Assert.Equal(AppSearch.Limit, groups[1].Hits.Count); // sursa a dat 7, rămân 5
    }

    [Fact]
    public async Task OtherwiseTheSourceOrderStaysAndEmptyGroupsAreLeftOut()
    {
        var search = new AppSearch([new Clients(), new Plates(), new NothingFound()]);

        Assert.Equal(["Clienți", "Vehicule"], (await search.FindAsync("log")).Select(g => g.Title));
        Assert.Empty(await search.FindAsync("b")); // sub două caractere
    }

    [Theory]
    [InlineData("  b \t 01\n log ", "b 01 log")]
    [InlineData("Brașov", "Brașov")]
    public void TheTextIsCleaned(string query, string clean) => Assert.Equal(clean, AppSearch.Clean(query));

    [Fact]
    public void TheTextIsCutAt80Characters() => Assert.Equal(80, AppSearch.Clean(new string('x', 200)).Length);

    [Theory]
    [InlineData("B 01-LOG", "b01log")]
    [InlineData("Brașov Ștefănești", "brasovstefanesti")]
    public void CodesAreComparedWithoutCaseDiacriticsSpacesAndDashes(string text, string normal) =>
        Assert.Equal(normal, AppSearch.Normalize(text));

    private sealed class Clients : ISearchSource
    {
        public string Title => "Clienți";

        public Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SearchHit>>([.. Enumerable.Range(1, 7).Select(i => new SearchHit($"Client {i} LOG SRL", $"clients/{i}"))]);
    }

    private sealed class Plates : ISearchSource
    {
        public string Title => "Vehicule";

        public Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SearchHit>>([new SearchHit("B 01 LOG", "vehicles?v=v1")]);
    }

    private sealed class NothingFound : ISearchSource
    {
        public string Title => "Nimic";

        public Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SearchHit>>([]);
    }
}
