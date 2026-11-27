using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Orders;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// <c>GET /api/orders/day</c>, pe datele fixe (ceasul la 18.11.2026, 17:00): comenzile zilei, cele mai noi
/// întâi, pe pagini, cu totalurile; filtrele (ziua, căutarea, zona, transportul, câte pe pagină);
/// transportul fiecărei comenzi, din planul de azi sau din planurile confirmate.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class OrdersDayApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    private TestBrowser browser = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
        await app.AddUsersAsync();
        browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task TheOrdersOfTheDayArePagedNewestFirstWithTheirTotals()
    {
        var (count, parcels, volume) = await TotalsAsync("2026-11-18");
        Assert.InRange(count, 41, 60); // trei pagini de câte 20
        var newest = await NumbersAsync("2026-11-18");

        var first = await browser.GetJsonAsync("/api/orders/day");
        Assert.Equal(newest.Take(20), Numbers(first));
        Assert.Equal(("2026-11-18", 1, 20), (first["date"]!.GetValue<string>(), first["page"]!.GetValue<int>(), first["perPage"]!.GetValue<int>()));
        Assert.Equal((count, parcels), (first["found"]!.GetValue<int>(), first["parcels"]!.GetValue<long>()));
        Assert.Equal(volume, first["volumeM3"]!.GetValue<double>(), 6);
        Assert.Equal([20, 50, 100], first["perPageChoices"]!.AsArray().Select(n => n!.GetValue<int>()));

        Assert.Equal(newest.Skip(40), Numbers(await browser.GetJsonAsync("/api/orders/day?page=3")));

        // după ultima pagină: ultima pagină
        var past = await browser.GetJsonAsync("/api/orders/day?page=9");
        Assert.Equal(newest.Skip(40), Numbers(past));
        Assert.Equal(3, past["page"]!.GetValue<int>());
    }

    [Fact]
    public async Task TheFiltersChooseTheOrders()
    {
        var (count, _, _) = await TotalsAsync("2026-11-17");
        var day = await browser.GetJsonAsync("/api/orders/day?date=2026-11-17&perPage=50");
        Assert.Equal(Math.Min(50, count), Numbers(day).Count);
        Assert.Equal(("2026-11-17", 50), (day["date"]!.GetValue<string>(), day["perPage"]!.GetValue<int>()));

        var odd = await browser.GetJsonAsync("/api/orders/day?date=2026-11-17&perPage=30"); // doar 20, 50 sau 100
        Assert.Equal((20, 20), (Numbers(odd).Count, odd["perPage"]!.GetValue<int>()));

        // căutarea: în număr, client și localitate, fără să conteze literele mari și spațiile din jur
        var (start, end) = Day("2026-11-18");
        var first = await database.QueryAsync(db => db.Orders // prima comandă primită azi
            .Where(order => order.ReceivedAt >= start && order.ReceivedAt < end)
            .OrderBy(order => order.Id)
            .FirstAsync());
        var client = first.Client;
        Assert.Equal(
            await NumbersAsync("2026-11-18", order => order.Client.Contains(client, StringComparison.OrdinalIgnoreCase)),
            Numbers(await browser.GetJsonAsync("/api/orders/day?q=" + Uri.EscapeDataString(" " + client.ToUpperInvariant() + " "))));

        // zona; una necunoscută e ca lipsă; zonele, pentru filtru, cu numele lor
        var zone = first.Zone;
        var byZone = await browser.GetJsonAsync($"/api/orders/day?zone={zone}&perPage=100");
        Assert.Equal(await NumbersAsync("2026-11-18", order => order.Zone == zone), Numbers(byZone));
        Assert.Contains(byZone["zones"]!.AsArray(), z => z!["value"]!.GetValue<string>() == zone && z["title"]!.GetValue<string>() == Logistics.Domain.Geo.Locations.Zones[zone]);
        Assert.Equal(20, Numbers(await browser.GetJsonAsync("/api/orders/day?zone=nicaieri")).Count);

        // o zi fără comenzi
        var empty = await browser.GetJsonAsync("/api/orders/day?date=2026-11-20");
        Assert.Empty(Numbers(empty));
        Assert.Equal(0, empty["found"]!.GetValue<int>());
    }

    [Fact]
    public async Task EachOrderShowsHowItLeaves()
    {
        var plan = await browser.GetJsonAsync("/api/plan");
        var fleet = plan["orders"]!.AsArray().Select(o => o!).Where(o => o["method"]!.GetValue<string>() == "flota").Select(o => o["id"]!.GetValue<string>()).ToList();
        Assert.NotEmpty(fleet);

        // transportul, ca filtru: doar comenzile de pe mașinile proprii
        var byMethod = await browser.GetJsonAsync("/api/orders/day?method=flota&perPage=100");
        var expected = await NumbersAsync("2026-11-18", order => fleet.Contains(order.Number));
        Assert.Equal(expected, Numbers(byMethod));
        Assert.Contains(byMethod["methods"]!.AsArray(), m => m!["value"]!.GetValue<string>() == "flota" && m["title"]!.GetValue<string>() == Method.Flota.Title);
        var transport = Order(byMethod, expected[0])["transport"]!;
        Assert.Equal(("flota", Method.Flota.Label, "flota", false), (transport["key"]!.GetValue<string>(), transport["label"]!.GetValue<string>(), transport["color"]!.GetValue<string>(), transport["tomorrow"]!.GetValue<bool>()));

        // comenzile intrate după ora limită sunt ale planului de mâine
        var tomorrow = plan["tomorrow"]!.AsArray().Select(o => o!["id"]!.GetValue<string>()).ToList();
        if (tomorrow.Count > 0)
        {
            var late = Order(await browser.GetJsonAsync("/api/orders/day?method=maine&perPage=100"), tomorrow[0])["transport"]!;
            Assert.True(late["tomorrow"]!.GetValue<bool>());
            Assert.StartsWith("Intrată după", late["reason"]!.GetValue<string>(), StringComparison.Ordinal);
        }

        // o zi trecută, fără plan confirmat: nu se știe
        var unknown = (await browser.GetJsonAsync("/api/orders/day?date=2026-11-14"))["orders"]![0]!["transport"]!;
        Assert.Null(unknown["key"]);
        Assert.Equal(("—", "Planul zilei nu a fost confirmat"), (unknown["label"]!.GetValue<string>(), unknown["reason"]!.GetValue<string>()));

        // un transport fără comenzi (platforma, după ce le mutăm la curier): nicio comandă
        var platform = plan["orders"]!.AsArray().Where(o => o!["method"]!.GetValue<string>() == "platforma").Select(o => (JsonNode?)o!["id"]!.GetValue<string>()).ToArray();
        if (platform.Length > 0)
        {
            await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(platform), ["target"] = "curier" });
        }
        Assert.Empty(Numbers(await browser.GetJsonAsync("/api/orders/day?method=platforma")));

        // unul necunoscut e ca lipsă
        Assert.Equal(Numbers(await browser.GetJsonAsync("/api/orders/day")), Numbers(await browser.GetJsonAsync("/api/orders/day?method=nimeni-aici")));
    }

    [Fact]
    public async Task EachOrderHasItsClientPlaceZoneParcelsAndVolume()
    {
        var number = (await NumbersAsync("2026-11-18"))[0];
        var order = await database.QueryAsync(db => db.Orders.SingleAsync(o => o.Number == number));
        var shown = Order(await browser.GetJsonAsync("/api/orders/day"), number);

        Assert.Equal((order.Client, order.City, order.County), (shown["client"]!.GetValue<string>(), shown["city"]!.GetValue<string>(), shown["county"]!.GetValue<string>()));
        Assert.Equal((order.Zone, Logistics.Domain.Geo.Locations.Zones[order.Zone]), (shown["zone"]!.GetValue<string>(), shown["zoneName"]!.GetValue<string>())); // numele zonei, nu doar cheia
        Assert.Equal((order.Parcels, order.VolumeM3), (shown["parcels"]!.GetValue<int>(), shown["volumeM3"]!.GetValue<double>()));
        Assert.Equal(RomanianClock.Of(order.ReceivedAt), shown["receivedAt"]!.GetValue<DateTimeOffset>()); // ora României
    }

    [Fact]
    public async Task ASearchHitOpensTheListWithTheOrder()
    {
        var number = (await NumbersAsync("2026-11-17"))[0];
        var hit = (await browser.GetJsonAsync("/api/search?q=" + Uri.EscapeDataString(number)))["groups"]![0]!["hits"]![0]!;
        var url = hit["url"]!.GetValue<string>();
        Assert.StartsWith("orders?", url, StringComparison.Ordinal); // pagina Comenzi, cu filtrele ei

        var filters = url["orders".Length..]; // ?date=…&q=…
        Assert.Equal([number], Numbers(await browser.GetJsonAsync("/api/orders/day" + filters)));
    }

    private static List<string> Numbers(JsonNode page) => [.. page["orders"]!.AsArray().Select(o => o!["number"]!.GetValue<string>())];

    private static JsonNode Order(JsonNode page, string number) =>
        page["orders"]!.AsArray().Single(o => o!["number"]!.GetValue<string>() == number)!;

    private async Task<(int Count, long Parcels, double Volume)> TotalsAsync(string day)
    {
        var (start, end) = Day(day);

        return await database.QueryAsync(async db =>
        {
            var orders = db.Orders.Where(order => order.ReceivedAt >= start && order.ReceivedAt < end);

            return (await orders.CountAsync(), await orders.SumAsync(order => (long)order.Parcels), await orders.SumAsync(order => order.VolumeM3));
        });
    }

    // numerele comenzilor zilei, cele mai noi întâi, care trec de filtru
    private async Task<List<string>> NumbersAsync(string day, Func<OrderRow, bool>? where = null)
    {
        var (start, end) = Day(day);
        var orders = await database.QueryAsync(db => db.Orders
            .Where(order => order.ReceivedAt >= start && order.ReceivedAt < end)
            .OrderByDescending(order => order.ReceivedAt).ThenByDescending(order => order.Id)
            .ToListAsync());

        return [.. orders.Where(where ?? (_ => true)).Select(order => order.Number)];
    }

    // ziua din România, ca în adresa paginii
    private static (DateTimeOffset Start, DateTimeOffset End) Day(string day) => RomanianClock.Day(DateOnly.Parse(day, CultureInfo.InvariantCulture));
}
