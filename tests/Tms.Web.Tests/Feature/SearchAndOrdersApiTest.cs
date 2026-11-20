using System.Net;
using Tms.Tests.Support;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Căutarea aplicației (Ctrl K) și API-ul comenzilor, prin HTTP (din <c>AppSmokeTest.php</c>:
/// <c>testSearchFindsOrdersShipmentsAndVehicles</c> și <c>testOrdersAndRoutesApi</c>; expedierile,
/// vehiculele și drumurile vin cu modulele lor). Plus „De rezolvat”, gol cât timp niciun modul
/// portat nu are ce raporta.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class SearchAndOrdersApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TmsApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task SearchFindsOrders()
    {
        using var browser = await AdminAsync();

        var orders = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=cmd-3000")).Body!["groups"]!.AsArray();
        Assert.Equal("Comenzi", orders[0]!["title"]!.GetValue<string>());
        Assert.Equal(5, orders[0]!["hits"]!.AsArray().Count); // cel mult AppSearch.Limit pe sursă
        Assert.Equal(["title", "detail", "hint", "url"], orders[0]!["hits"]![0]!.AsObject().Select(p => p.Key));

        var order = TestData.Orders()[0];
        var number = order.GetString("number");
        var exact = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=" + Uri.EscapeDataString(number))).Body!["groups"]![0]!["hits"]![0]!;
        Assert.Equal(number, exact["title"]!.GetValue<string>()); // numărul întreg, primul
        Assert.Equal($"orders?date={order.GetString("received_at")[..10]}&q={number}", exact["url"]!.GetValue<string>());

        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/search?q=c")).Body!["groups"]!.AsArray()); // sub două caractere: nimic
        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/search?q[]=cmd")).Body!["groups"]!.AsArray()); // nu e text
        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/search?q=nu-exista-nicaieri")).Body!["groups"]!.AsArray());
    }

    [Fact]
    public async Task TheExactNumberComesFirstThenTheNewest()
    {
        // „X-1” e mai veche decât „X-10” și „X-11”, dar e scrisă întreagă
        foreach (var (number, received) in new[] { ("X-1", "2026-11-01 08:00:00"), ("X-10", "2026-11-10 08:00:00"), ("X-11", "2026-11-11 08:00:00") })
        {
            await database.ExecuteAsync(
                """
                INSERT INTO orders (number, received_at, client, city, county, zone, lat, lng, parcels, weight_kg, volume_m3, packages)
                VALUES (@number, @received::timestamp, 'Client Test SRL', 'Brașov', 'BV', 'centru', 45.6, 25.6, 1, 10, 0.1, '[]')
                """,
                new { number, received });
        }
        using var browser = await AdminAsync();

        var hits = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=x-1")).Body!["groups"]![0]!["hits"]!.AsArray();
        Assert.Equal(["X-1", "X-11", "X-10"], hits.Select(h => h!["title"]!.GetValue<string>()));
        Assert.Equal(("Client Test SRL · Brașov, BV", "01.11.2026, 08:00"), (hits[0]!["detail"]!.GetValue<string>(), hits[0]!["hint"]!.GetValue<string>()));
    }

    [Fact]
    public async Task SearchWithoutAnAccountIs401()
    {
        using var browser = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=cmd-3000")).Status);
    }

    [Fact]
    public async Task OrdersApi()
    {
        using var browser = await AdminAsync();

        var missing = await browser.JsonAsync(HttpMethod.Get, "/api/orders");
        Assert.Equal(HttpStatusCode.BadRequest, missing.Status);
        Assert.Equal("""{"error":"Parametrii from și to trebuie să fie de forma YYYY-MM-DD HH:MM:SS."}""", missing.Text);

        // până la 17.11 seara: comenzile din 18.11 (sunt în datele de test) rămân afară
        var orders = (await browser.JsonAsync(HttpMethod.Get, "/api/orders?from=" + Uri.EscapeDataString("2026-11-17 00:00:00") + "&to=" + Uri.EscapeDataString("2026-11-17 23:59:59"))).Body!.AsArray();
        Assert.NotEmpty(orders);
        Assert.Equal(
            ["number", "received_at", "client", "city", "county", "zone", "lat", "lng", "parcels", "weight_kg", "volume_m3", "packages"],
            orders[0]!.AsObject().Select(p => p.Key));
        Assert.Equal(
            orders.Select(o => o!["received_at"]!.GetValue<string>()).Order(StringComparer.Ordinal),
            orders.Select(o => o!["received_at"]!.GetValue<string>())); // în ordinea primirii
        Assert.All(orders, o => Assert.StartsWith("2026-11-17 ", o!["received_at"]!.GetValue<string>(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task NothingToSolveYet()
    {
        using var browser = await AdminAsync();

        Assert.Equal("""{"items":[],"counts":{"critical":0,"warning":0,"info":0}}""", (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Text);
    }

    private async Task<TestBrowser> AdminAsync()
    {
        var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");

        return browser;
    }
}
