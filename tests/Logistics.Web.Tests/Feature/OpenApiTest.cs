using System.Net;
using Logistics.Tests.Support;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Contractul API-ului (<c>src/Logistics.Web/openapi.json</c>), din care aplicația React își face
/// tipurile (<c>npm run api</c> în <c>web/</c>): documentul OpenAPI al aplicației, doar <c>/api/*</c>.
/// O schimbare a API-ului schimbă documentul; se acceptă cu <c>LOGISTICS_UPDATE_SNAPSHOTS=1</c>, iar
/// diferența se citește în git.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class OpenApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task TheContractIsTheApiOfTheApp()
    {
        using var browser = app.Browser();
        await browser.LoginAsync(TestPeople.Dispatcher.Email!);

        var document = await browser.JsonAsync(HttpMethod.Get, "/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, document.Status);
        Assert.All(document.Body!["paths"]!.AsObject(), path => Assert.StartsWith("/api/", path.Key, StringComparison.Ordinal));
        Snapshot.MatchesFile("src/Logistics.Web/openapi.json", document.Body);
    }

    [Fact]
    public void EachTypeOfTheAppHasItsOwnName()
    {
        // contractul numește o schemă după numele tipului: două tipuri cu același nume (din funcții diferite)
        // ar ajunge o singură schemă, iar aplicația React ar primi pentru unul forma celuilalt (cele imbricate
        // sunt ale compilatorului, pentru blocurile extension)
        var shared = typeof(Program).Assembly.GetExportedTypes()
            .Where(type => !type.IsNested)
            .GroupBy(type => type.Name)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key);

        Assert.Empty(shared);
    }
}
