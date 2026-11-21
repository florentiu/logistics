using System.Text.Json.Nodes;
using Logistics.Tests.Support;
using Logistics.Web.Modules.Orders.Infrastructure;
using Logistics.Web.Tests.Support;
using SearchOfOrders = Logistics.Web.Modules.Orders.Infrastructure.OrderSearch;

namespace Logistics.Web.Tests.Snapshots;

/// <summary>Căutarea comenzilor (după zi, text și zonă), față de instantaneul cautare-comenzi.</summary>
[Collection(DatabaseTests.Name)]
public sealed class OrderSearchSnapshotTest(TestDatabase database) : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task OrderSearch()
    {
        var search = new SearchOfOrders(database.Database);
        async Task<JsonArray> Numbers(OrderFilter filter) =>
            new([.. (await search.FindAsync(filter, "id")).Select(r => (JsonNode?)r.Number)]);
        var first = (await search.FindAsync(SearchOfOrders.Filter(null, null, null), "id", limit: 1))[0];

        Snapshot.Matches("cautare-comenzi", new JsonObject
        {
            ["day"] = await Numbers(SearchOfOrders.Filter(new DateOnly(2026, 11, 18), null, null)),
            ["search"] = await Numbers(SearchOfOrders.Filter(null, "Bra", null)),
            ["zone"] = await Numbers(SearchOfOrders.Filter(new DateOnly(2026, 11, 17), null, "banat")),
            ["all"] = await Numbers(SearchOfOrders.Filter(new DateOnly(2026, 11, 16), "SRL", "muntenia")),
            ["present"] = SearchOfOrders.Present(first),
        });
    }
}
