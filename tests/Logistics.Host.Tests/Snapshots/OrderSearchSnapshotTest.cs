using System.Text.Json.Nodes;
using Logistics.Host.Tests.Support;
using Logistics.Orders.Domain;
using Logistics.Orders.Http;
using Logistics.Orders.Infrastructure;
using Logistics.Tests.Support;

namespace Logistics.Host.Tests.Snapshots;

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
        var search = new OrderSearch(database.Database);
        async Task<JsonArray> Numbers(OrderQuery query) =>
            new([.. (await search.FindAsync(query, OrderSort.Oldest)).Select(r => (JsonNode?)r.Number)]);
        var first = (await search.FindAsync(new OrderQuery(), OrderSort.Oldest, limit: 1))[0];

        Snapshot.Matches("cautare-comenzi", new JsonObject
        {
            ["day"] = await Numbers(new OrderQuery { Day = new DateOnly(2026, 11, 18) }),
            ["search"] = await Numbers(new OrderQuery { Text = "Bra" }),
            ["zone"] = await Numbers(new OrderQuery { Day = new DateOnly(2026, 11, 17), Zone = "banat" }),
            ["all"] = await Numbers(new OrderQuery { Day = new DateOnly(2026, 11, 16), Text = "SRL", Zone = "muntenia" }),
            ["present"] = OrderJson.Present(first),
        });
    }
}
