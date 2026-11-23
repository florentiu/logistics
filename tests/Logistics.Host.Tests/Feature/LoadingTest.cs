using System.Net;
using System.Text.Json.Nodes;
using Logistics.Host.Tests.Support;
using Logistics.Kernel;
using Logistics.Loading.Domain;
using Logistics.Platform.Modules;
using Logistics.Warehouse.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Host.Tests.Feature;

/// <summary>
/// Încărcarea pe curse, prin HTTP: planul confirmat al
/// zilei are o cursă a unei mașini (două opriri) și o comandă printr-un transportator. Cursa are
/// ultima oprire întâi; o încărcătură pleacă doar când tot e cules, iar atunci marfa iese din
/// depozit. Fără modulul Încărcare, nici pagina, nici API-ul nu există. Și ce arată pagina pentru
/// fiecare încărcătură.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class LoadingTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    private TestBrowser browser = null!;

    private string vehicle = "";
    private string plate = "";
    private string first = "";
    private string second = "";
    private string carrier = "";

    private string Trip => $"flota:{vehicle}";

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
        await app.AddUsersAsync();

        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        foreach (var location in new[] { Location.Receiving(), Location.Dispatch(), Location.Rack("A", 1, 1) })
        {
            await warehouse.SaveLocationAsync(location);
        }
        var at = RomanianClock.At(new DateTime(2026, 11, 17, 10, 0, 0));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Receipt, "SKU-1", "Tricouri din bumbac", "BUC", 50, null, Location.ReceivingCode, "AVZ-1", "Ana Test"));
        await warehouse.RecordAsync(new StockMove(at, MoveKind.Putaway, "SKU-1", "Tricouri din bumbac", "BUC", 50, Location.ReceivingCode, "A-01-1", "AVZ-1", "Ana Test"));

        // trei comenzi fixe ale zilei, cu produse din ERP, în planul confirmat la 16:30
        var numbers = (await database.RowsAsync("SELECT number FROM orders WHERE received_at >= '2026-11-18 00:00:00' ORDER BY received_at LIMIT 3")).Select(r => r!["number"]!.GetValue<string>()).ToList();
        (first, second, carrier) = (numbers[0], numbers[1], numbers[2]);
        await database.ExecuteAsync("UPDATE orders SET lines = '[{\"sku\":\"SKU-1\",\"name\":\"Tricouri din bumbac\",\"qty\":2}]' WHERE number = ANY(@numbers)", new { numbers = numbers.ToArray() });
        var truck = (await database.RowsAsync("SELECT id, plate FROM vehicles ORDER BY sort LIMIT 1"))[0]!;
        (vehicle, plate) = (truck["id"]!.GetValue<string>(), truck["plate"]!.GetValue<string>());
        await database.ExecuteAsync("INSERT INTO plans (plan_date, confirmed_at) VALUES ('2026-11-18', '2026-11-18 16:30:00')");
        await database.ExecuteAsync(
            """
            INSERT INTO plan_items (plan_date, order_number, method, vehicle_id, stop, reason) VALUES
                ('2026-11-18', @first, 'flota', @vehicle, 1, ''),
                ('2026-11-18', @second, 'flota', @vehicle, 2, ''),
                ('2026-11-18', @carrier, 'platforma', NULL, NULL, '')
            """,
            new { first, second, carrier, vehicle });

        browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare")).Status);
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task ATripLeavesWhenAllItsOrdersArePicked()
    {
        var loads = await LoadsAsync();
        Assert.Equal([second, first], loads.Single(l => l.Key == Trip).Orders.Select(o => o.Order.Number)); // ultima oprire intră prima
        Assert.Equal("Platformă curierat", loads.Single(l => l.Key == "platforma").Title);

        var page = await PageAsync("/warehouse/loading"); // implicit: ultimul plan confirmat
        Assert.Contains("confirmat la 18.11 16:30", page, StringComparison.Ordinal);
        Assert.Contains($"<h2 id=\"load-title-{Trip}\">{plate}</h2>", page, StringComparison.Ordinal);
        Assert.Contains("Platformă curierat", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf($">{second}<", StringComparison.Ordinal) < page.IndexOf($">{first}<", StringComparison.Ordinal), "ultima oprire intră prima");

        Assert.Equal($"{plate}: 2 comenzi nu sunt culese ({second}, {first}). Culege-le întâi.", await RefusedAsync("2026-11-18", Trip));

        foreach (var number in new[] { first, second })
        {
            var id = await database.ValueAsync<int>("SELECT id FROM picks WHERE order_number = @number", new { number });
            Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick")).Status);
        }
        Assert.Equal(LoadStatus.Ready, (await LoadsAsync()).Single(l => l.Key == Trip).Status); // gata de încărcare
        Assert.Contains("Gata de încărcare", await PageAsync("/warehouse/loading?date=2026-11-18"), StringComparison.Ordinal);

        var loaded = (await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = "2026-11-18", ["load"] = Trip })).Body!["load"]!;
        Assert.Equal((Trip, plate, "loaded", 2), (loaded["key"]!.GetValue<string>(), loaded["title"]!.GetValue<string>(), loaded["status"]!.GetValue<string>(), loaded["orders"]!.GetValue<int>()));
        await RefusedAsync("2026-11-18", Trip); // deja încărcată

        Assert.Equal("""[{"status":"loaded"},{"status":"loaded"}]""", (await database.RowsAsync("SELECT status FROM picks WHERE order_number = ANY(@numbers)", new { numbers = new[] { first, second } })).ToJsonString());
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM stock WHERE location = 'EXPEDIERE'")); // marfa a ieșit din depozit
        Assert.Equal(1, await database.ValueAsync<int>("SELECT count(*) FROM loads WHERE plan_date = '2026-11-18' AND title = @plate AND user_name = 'Ana Test'", new { plate }));
        Assert.Equal(1, await database.ValueAsync<int>("SELECT count(*) FROM history WHERE action = 'load.done' AND subject = @plate", new { plate }));
        Assert.Equal(1, (await LoadsAsync()).Count(l => l.Status == LoadStatus.Loaded));
        Assert.Contains("1 din 2 încărcate", await PageAsync("/warehouse/loading"), StringComparison.Ordinal);

        // transportatorul: o comandă cu trei colete
        var picked = await database.ValueAsync<int>("SELECT id FROM picks WHERE order_number = @carrier", new { carrier });
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{picked}/pick")).Status);
        var platform = (await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = "2026-11-18", ["load"] = "platforma" })).Body!["load"]!;
        Assert.Equal((1, 3), (platform["orders"]!.GetValue<int>(), platform["parcels"]!.GetValue<int>()));
    }

    [Fact]
    public async Task WhatCannotBeLoaded()
    {
        Assert.Equal($"Platformă curierat: comanda {carrier} nu e culeasă. Culege-o întâi.", await RefusedAsync("2026-11-18", "platforma"));
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = "ieri", ["load"] = "platforma" })).Status); // nu e o zi
        Assert.Equal("Alege planul (ziua) și încărcătura.", await RefusedAsync("2026-11-18", ""));
        Assert.Equal("Nu există încărcătura aceasta în planul confirmat din 17.11.2026.", await RefusedAsync("2026-11-17", "platforma"));
        Assert.Contains("Planul din 17.11.2026 nu e confirmat", await PageAsync("/warehouse/loading?date=2026-11-17"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachLoadShowsItsOrdersInLoadingOrderAndWhatIsLeftToPick()
    {
        await database.ExecuteAsync("UPDATE vehicles SET driver = 'Ion Pop' WHERE id = @vehicle", new { vehicle });
        var page = await PageAsync("/warehouse/loading?date=2026-11-18");

        Assert.Contains("<title>Încărcare · Logistics</title>", page, StringComparison.Ordinal);
        Assert.Contains("value=\"2026-11-18\"", page, StringComparison.Ordinal);
        Assert.Contains("0 din 2 încărcate", page, StringComparison.Ordinal);
        var trip = Card(page, Trip);
        Assert.Contains($"data-load=\"{Trip}\" data-date=\"2026-11-18\" data-title=\"{plate}\"", trip, StringComparison.Ordinal);
        Assert.Matches("Ion Pop\\s*· 2 comenzi\\s*· \\d+ colete", trip);
        Assert.Contains("2 comenzi de cules", trip, StringComparison.Ordinal);
        Assert.Contains("class=\"status-chip is-warning\"", trip, StringComparison.Ordinal);
        Assert.Contains("data-action=\"load\" disabled=\"disabled\">Confirmă încărcarea</button>", trip, StringComparison.Ordinal);
        Assert.Contains(">Oprirea</th>", trip, StringComparison.Ordinal);
        Assert.Matches($"<td class=\"num cell-muted\">1</td>\\s*<td class=\"num d-none d-sm-table-cell\">2</td>\\s*<td>\\s*<span class=\"load-order-number mono fw-medium\">{second}</span>", trip);
        Assert.Contains("Se încarcă în ordinea de sus", trip, StringComparison.Ordinal);

        var carrierLoad = Card(page, "platforma");
        Assert.Matches("Transportator\\s*· o comandă\\s*· 3 colete", carrierLoad);
        Assert.DoesNotContain("Oprirea", carrierLoad, StringComparison.Ordinal);
        Assert.DoesNotContain("Se încarcă în ordinea de sus", carrierLoad, StringComparison.Ordinal);

        // culese: gata; încărcate: cine și când
        foreach (var number in new[] { first, second })
        {
            var id = await database.ValueAsync<int>("SELECT id FROM picks WHERE order_number = @number", new { number });
            await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick");
        }
        var readyPage = await PageAsync("/warehouse/loading");
        Assert.Contains("0 din 2 încărcate", readyPage, StringComparison.Ordinal); // gata nu înseamnă încărcată
        var ready = Card(readyPage, Trip);
        Assert.Contains("data-action=\"load\">Confirmă încărcarea</button>", ready, StringComparison.Ordinal);
        Assert.Contains("class=\"status-chip is-accent\"", ready, StringComparison.Ordinal);
        await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = "2026-11-18", ["load"] = Trip });
        var gone = Card(await PageAsync("/warehouse/loading"), Trip);
        Assert.Contains("<span class=\"small text-body-secondary\">la 18.11 17:00, Ana Test</span>", gone, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"load\"", gone, StringComparison.Ordinal);

        // fără șofer: „Mașina proprie”; fără niciun plan confirmat: nimic de încărcat
        await database.ExecuteAsync("UPDATE vehicles SET driver = NULL WHERE id = @vehicle", new { vehicle });
        Assert.Matches("Mașina proprie\\s*· 2 comenzi", Card(await PageAsync("/warehouse/loading"), Trip));
        await database.ExecuteAsync("DELETE FROM loads; DELETE FROM plan_items; DELETE FROM plans");
        var none = await PageAsync("/warehouse/loading");
        Assert.Contains("Niciun plan confirmat încă.", none, StringComparison.Ordinal);
        Assert.Contains("value=\"\"", none, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutTheLoadingModuleThereIsNoLoadingApi()
    {
        await new ModuleChoice(database.Database).SaveAsync(["inbound", "warehouse", "orders", "planning", "fleet", "history"]);

        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = "2026-11-18", ["load"] = "platforma" })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/warehouse/loading")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare")).Status); // depozitul merge mai departe, cu încărcarea pe comandă
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/warehouse/picking")).StatusCode);

        // fără Depozit, nici Încărcarea (are nevoie de ce e cules)
        await new ModuleChoice(database.Database).SaveAsync(["inbound", "orders", "planning", "fleet", "loading", "history"]);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = "2026-11-18", ["load"] = "platforma" })).Status);
    }

    private async Task<IReadOnlyList<Load>> LoadsAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<LoadingService>().LoadsAsync(new DateOnly(2026, 11, 18));
    }

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    // secțiunea unei încărcături din pagină
    private static string Card(string page, string key)
    {
        var start = page.IndexOf($"data-load=\"{key}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, $"Lipsește {key}");
        var end = page.IndexOf("</section>", start, StringComparison.Ordinal);

        return page[page.LastIndexOf("<section", start, StringComparison.Ordinal)..end];
    }

    private async Task<string> RefusedAsync(string date, string load)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = date, ["load"] = load });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);

        return answer.Body!["detail"]!.GetValue<string>();
    }
}
