using System.Text.Json.Nodes;
using Tms.Tests.Support;
using Tms.Web.Modules.Orders.Infrastructure;
using SearchOfOrders = Tms.Web.Modules.Orders.Infrastructure.OrderSearch;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Characterization;

/// <summary>
/// Căutarea comenzilor, față de ce a fotografiat PHP în cautare-comenzi.json
/// (<c>OrdersAndRoutingCharacterizationTest::testOrderSearch</c>).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class OrderSearchCharacterizationTest(TestDatabase database) : IAsyncLifetime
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
            new([.. (await search.RowsAsync(filter, "id", columns: "number")).Select(r => (JsonNode?)r.GetString("number"))]);
        var first = (await search.RowsAsync(SearchOfOrders.Filter(null, null, null), "id", limit: 1))[0];

        Golden.AssertMatches("cautare-comenzi", new JsonObject
        {
            ["day"] = await Numbers(SearchOfOrders.Filter(new DateOnly(2026, 11, 18), null, null)),
            ["search"] = await Numbers(SearchOfOrders.Filter(null, "Bra", null)),
            ["zone"] = await Numbers(SearchOfOrders.Filter(new DateOnly(2026, 11, 17), null, "banat")),
            ["all"] = await Numbers(SearchOfOrders.Filter(new DateOnly(2026, 11, 16), "SRL", "muntenia")),
            ["present"] = SearchOfOrders.Present(first),
        });
    }
}
