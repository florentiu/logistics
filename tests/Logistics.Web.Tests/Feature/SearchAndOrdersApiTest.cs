using System.Net;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Orders;
using Logistics.Tests.Support;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Căutarea aplicației (Ctrl K) și API-ul comenzilor, prin HTTP (expedierile, vehiculele și
/// drumurile au testele modulelor lor). Plus „De rezolvat”, gol cât timp niciun modul nu are ce
/// raporta.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class SearchAndOrdersApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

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
        Assert.Equal(["title", "url", "detail", "hint"], orders[0]!["hits"]![0]!.AsObject().Select(p => p.Key)); // ca SearchHit

        var order = TestData.Orders()[0];
        var number = order.Number;
        var exact = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=" + Uri.EscapeDataString(number))).Body!["groups"]![0]!["hits"]![0]!;
        Assert.Equal(number, exact["title"]!.GetValue<string>()); // numărul întreg, primul
        Assert.Equal($"orders?date={order.ReceivedAt:yyyy-MM-dd}&q={number}", exact["url"]!.GetValue<string>());

        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/search?q=c")).Body!["groups"]!.AsArray()); // sub două caractere: nimic
        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/search")).Body!["groups"]!.AsArray()); // fără text
        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/search?q=nu-exista-nicaieri")).Body!["groups"]!.AsArray());
    }

    [Fact]
    public async Task SearchFindsVehiclesWhateverTheSpacesAndCase()
    {
        using var browser = await AdminAsync();
        var vehicle = TestData.Fleet()[0];
        var plate = vehicle.Plate;

        var groups = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=" + Uri.EscapeDataString(plate.Replace(" ", "", StringComparison.Ordinal).ToLowerInvariant()))).Body!["groups"]!.AsArray();
        var vehicles = groups.Single(g => g!["title"]!.GetValue<string>() == "Vehicule")!;

        Assert.Equal(plate, vehicles["hits"]![0]!["title"]!.GetValue<string>()); // fără spații și cu litere mici, același număr
        Assert.Equal("trips?v=" + vehicle.Id, vehicles["hits"]![0]!["url"]!.GetValue<string>()); // cursa mașinii
        Assert.Equal("Vehicule", groups[0]!["title"]!.GetValue<string>()); // numărul începe cu textul căutat: grupul lui primul
        Assert.EndsWith(" m³", vehicles["hits"]![0]!["hint"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheExactNumberComesFirstThenTheNewest()
    {
        // „X-1” e mai veche decât „X-10” și „X-11”, dar e scrisă întreagă
        foreach (var (number, received) in new[] { ("X-1", new DateTime(2026, 11, 1, 8, 0, 0)), ("X-10", new DateTime(2026, 11, 10, 8, 0, 0)), ("X-11", new DateTime(2026, 11, 11, 8, 0, 0)) })
        {
            await database.ChangeAsync(db =>
            {
                db.Orders.Add(new OrderRow
                {
                    Number = number,
                    ReceivedAt = RomanianClock.At(received),
                    Client = "Client Test SRL",
                    City = "Brașov",
                    County = "BV",
                    Zone = "centru",
                    Lat = 45.6,
                    Lng = 25.6,
                    Parcels = 1,
                    WeightKg = 10,
                    VolumeM3 = 0.1,
                    Packages = "[]",
                });

                return Task.CompletedTask;
            });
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
        Assert.StartsWith("Parametrii from și to sunt ore ISO 8601", missing.Body!["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.JsonAsync(HttpMethod.Get, "/api/orders?from=2026-11-17%2000:00:00&to=2026-11-18%2000:00:00")).Status); // fără T: nu e ISO 8601

        // până la 17.11 seara: comenzile din 18.11 (sunt în datele de test) rămân afară
        var orders = (await browser.JsonAsync(HttpMethod.Get, "/api/orders?from=2026-11-17T00:00:00&to=2026-11-18T00:00:00")).Body!.AsArray();
        var sameWithOffset = (await browser.JsonAsync(HttpMethod.Get, "/api/orders?from=" + Uri.EscapeDataString("2026-11-16T22:00:00Z") + "&to=" + Uri.EscapeDataString("2026-11-18T00:00:00+02:00"))).Body!.AsArray();
        Assert.Equal(orders.Count, sameWithOffset.Count); // același interval, scris cu fusul
        Assert.NotEmpty(orders);
        Assert.Equal(
            ["number", "received_at", "client", "city", "county", "zone", "lat", "lng", "parcels", "weight_kg", "volume_m3", "packages"],
            orders[0]!.AsObject().Select(p => p.Key));
        Assert.Equal(
            orders.Select(o => o!["received_at"]!.GetValue<string>()).Order(StringComparer.Ordinal),
            orders.Select(o => o!["received_at"]!.GetValue<string>())); // în ordinea primirii
        Assert.All(orders, o => Assert.Matches("^2026-11-17T[0-9:]{8}\\+02:00$", o!["received_at"]!.GetValue<string>()));
    }

    [Fact]
    public async Task AttentionCountsWhatThereIsToSolve()
    {
        using var browser = await AdminAsync();

        var attention = (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!;
        var items = attention["items"]!.AsArray();
        Assert.Equal(["key", "severity", "severityTitle", "title", "detail", "url"], items[0]!.AsObject().Select(p => p.Key));
        Assert.Equal(
            ["critical", "warning", "info"],
            attention["counts"]!.AsObject().Select(p => p.Key));
        Assert.Equal(items.Count, attention["counts"]!.AsObject().Sum(c => c.Value!.GetValue<int>()));
    }

    private async Task<TestBrowser> AdminAsync()
    {
        var browser = app.Browser();
        await browser.LoginAsync("admin@example.com");

        return browser;
    }
}
