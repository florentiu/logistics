using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Loading;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Infrastructure.Planning;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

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

    private static readonly DateOnly Day = new(2026, 11, 18);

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
        var start = RomanianClock.At(Day.ToDateTime(TimeOnly.MinValue));
        var numbers = await database.QueryAsync(db => db.Orders.Where(o => o.ReceivedAt >= start).OrderBy(o => o.ReceivedAt).Take(3).Select(o => o.Number).ToArrayAsync());
        (first, second, carrier) = (numbers[0], numbers[1], numbers[2]);
        await database.ChangeAsync(db => db.Orders
            .Where(o => numbers.Contains(o.Number))
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.Lines, """[{"sku":"SKU-1","name":"Tricouri din bumbac","qty":2}]""")));
        var truck = await database.QueryAsync(db => db.Vehicles.OrderBy(v => v.Sort).Select(v => new { v.Id, v.Plate }).FirstAsync());
        (vehicle, plate) = (truck.Id, truck.Plate);
        await database.ChangeAsync(db =>
        {
            db.Plans.Add(new PlanRow { PlanDate = Day, ConfirmedAt = RomanianClock.At(new DateTime(2026, 11, 18, 16, 30, 0)) });
            db.PlanItems.AddRange(
                new PlanItemRow { PlanDate = Day, Position = 1, OrderNumber = first, Method = "flota", VehicleId = vehicle, Stop = 1, Reason = "" },
                new PlanItemRow { PlanDate = Day, Position = 2, OrderNumber = second, Method = "flota", VehicleId = vehicle, Stop = 2, Reason = "" },
                new PlanItemRow { PlanDate = Day, Position = 3, OrderNumber = carrier, Method = "platforma", Reason = "" });

            return Task.CompletedTask;
        });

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
            var id = await PickIdAsync(number);
            Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick")).Status);
        }
        Assert.Equal(LoadStatus.Ready, (await LoadsAsync()).Single(l => l.Key == Trip).Status); // gata de încărcare
        Assert.Contains("Gata de încărcare", await PageAsync("/warehouse/loading?date=2026-11-18"), StringComparison.Ordinal);

        var loaded = (await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = "2026-11-18", ["load"] = Trip })).Body!["load"]!;
        Assert.Equal((Trip, plate, "loaded", 2), (loaded["key"]!.GetValue<string>(), loaded["title"]!.GetValue<string>(), loaded["status"]!.GetValue<string>(), loaded["orders"]!.GetValue<int>()));
        await RefusedAsync("2026-11-18", Trip); // deja încărcată

        string[] trip = [first, second];
        Assert.Equal("""[{"status":"loaded"},{"status":"loaded"}]""", (await database.RowsAsync(db => db.Picks.Where(p => trip.Contains(p.OrderNumber)).Select(p => new { p.Status }))).ToJsonString());
        Assert.Equal(0, await database.QueryAsync(db => db.Stock.CountAsync(s => s.Location == "EXPEDIERE"))); // marfa a ieșit din depozit
        Assert.Equal(1, await database.QueryAsync(db => db.Loads.CountAsync(l => l.PlanDate == Day && l.Title == plate && l.UserName == "Ana Test")));
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(h => h.Action == "load.done" && h.Subject == plate)));
        Assert.Equal(1, (await LoadsAsync()).Count(l => l.Status == LoadStatus.Loaded));
        Assert.Contains("1 din 2 încărcate", await PageAsync("/warehouse/loading"), StringComparison.Ordinal);

        // transportatorul: o comandă cu trei colete
        var picked = await PickIdAsync(carrier);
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
        await DriverAsync("Ion Pop");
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
            var id = await PickIdAsync(number);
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
        await DriverAsync(null);
        Assert.Matches("Mașina proprie\\s*· 2 comenzi", Card(await PageAsync("/warehouse/loading"), Trip));
        await database.ChangeAsync(async db =>
        {
            await db.Loads.ExecuteDeleteAsync();
            await db.PlanItems.ExecuteDeleteAsync();
            await db.Plans.ExecuteDeleteAsync();
        });
        var none = await PageAsync("/warehouse/loading");
        Assert.Contains("Niciun plan confirmat încă.", none, StringComparison.Ordinal);
        Assert.Contains("value=\"\"", none, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachTripOfTheFleetOpensIn3DInItsLoadingOrder()
    {
        // din listă: doar mașinile au încărcarea 3D, în ziua planului
        var list = await PageAsync("/warehouse/loading");
        Assert.Contains($"href=\"/warehouse/loading/{vehicle}?date=2026-11-18\"", Card(list, Trip), StringComparison.Ordinal);
        Assert.DoesNotContain("Încărcare 3D", Card(list, "platforma"), StringComparison.Ordinal);

        var page = await PageAsync($"/warehouse/loading/{vehicle}"); // implicit: ultimul plan confirmat
        Assert.Contains($"<title>Încărcare {plate} · Logistics</title>", page, StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse/loading\" class=\"tab\" data-label=\"Încărcare\" aria-current=\"page\"", page, StringComparison.Ordinal); // tabul din Depozit
        Assert.Contains("Planul din 18.11.2026 · confirmat la 18.11 16:30", page, StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse/loading?date=2026-11-18\">Toate încărcăturile</a>", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"load3d\" data-module=\"load-3d\">", page, StringComparison.Ordinal);
        Assert.Contains($"href=\"/warehouse/loading/{vehicle}?date=2026-11-18\" aria-current=\"page\">", page, StringComparison.Ordinal); // mașina, în lista din stânga
        Assert.DoesNotContain("Platformă curierat", page, StringComparison.Ordinal); // transportatorii rămân în listă

        // opririle în ordinea încărcării (ultima intră prima), cu starea culegerii
        Assert.True(page.IndexOf($"data-highlight=\"{second}\"", StringComparison.Ordinal) < page.IndexOf($"data-highlight=\"{first}\"", StringComparison.Ordinal), "ultima oprire intră prima");
        var stops = Between(page, "data-ref=\"stops\">", "</ol>");
        Assert.Equal(2, Count(stops, "<span class=\"status-chip is-warning\"><span class=\"statusbar-dot\" aria-hidden=\"true\"></span>De cules</span>"));
        Assert.Contains($"data-load=\"{Trip}\" data-date=\"2026-11-18\" data-title=\"{plate}\"", page, StringComparison.Ordinal);
        Assert.Contains("2 comenzi de cules", page, StringComparison.Ordinal);
        Assert.Contains("data-action=\"load\" disabled=\"disabled\">Confirmă încărcarea</button>", page, StringComparison.Ordinal);

        // duba pentru 3D: spațiul de încărcare și coletele comenzilor, în aceeași ordine
        var scene = JsonNode.Parse(Between(page, "<script type=\"application/json\" data-ref=\"scene\">", "</script>"))!;
        var load = (await LoadsAsync()).Single(l => l.Key == Trip);
        Assert.Equal(plate, scene["vehicle"]!["plate"]!.GetValue<string>());
        Assert.Equal(
            (load.Vehicle!.CargoL, load.Vehicle.CargoW, load.Vehicle.CargoH),
            (scene["vehicle"]!["cargo"]!["l"]!.GetValue<int>(), scene["vehicle"]!["cargo"]!["w"]!.GetValue<int>(), scene["vehicle"]!["cargo"]!["h"]!.GetValue<int>()));
        var orders = scene["orders"]!.AsArray();
        Assert.Equal([second, first], orders.Select(o => o!["id"]!.GetValue<string>()));
        Assert.Equal([2, 1], orders.Select(o => o!["stop"]!.GetValue<int>()));
        Assert.Equal(load.Orders.Select(o => o.Order.Packages.Count), orders.Select(o => o!["packages"]!.AsArray().Count));

        // altă zi, o mașină fără cursă, una care nu există
        Assert.Contains("Planul din 17.11.2026 nu e confirmat.", await PageAsync($"/warehouse/loading/{vehicle}?date=2026-11-17"), StringComparison.Ordinal);
        var idle = await database.QueryAsync(db => db.Vehicles.Where(v => v.Id != vehicle).OrderBy(v => v.Sort).Select(v => new { v.Id, v.Plate }).FirstAsync());
        var empty = await PageAsync($"/warehouse/loading/{idle.Id}");
        Assert.Contains($"{idle.Plate} nu are încărcătură în planul din 18.11.2026.", empty, StringComparison.Ordinal);
        Assert.Contains($"<option value=\"\" selected disabled>{idle.Plate} · fără încărcătură</option>", empty, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ref=\"scene\"", empty, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/warehouse/loading/nu-exista")).StatusCode);

        // fără niciun plan confirmat
        await database.ChangeAsync(async db =>
        {
            await db.PlanItems.ExecuteDeleteAsync();
            await db.Plans.ExecuteDeleteAsync();
        });
        Assert.Contains("Niciun plan confirmat încă.", await PageAsync($"/warehouse/loading/{vehicle}"), StringComparison.Ordinal);
    }

    private static string Between(string text, string start, string end)
    {
        var from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, $"Lipsește {start}");
        from += start.Length;

        return text[from..text.IndexOf(end, from, StringComparison.Ordinal)];
    }

    private static int Count(string text, string part) => (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;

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

    private Task DriverAsync(string? driver) =>
        database.ChangeAsync(db => db.Vehicles.Where(v => v.Id == vehicle).ExecuteUpdateAsync(set => set.SetProperty(v => v.Driver, driver)));

    private Task<long> PickIdAsync(string number) =>
        database.QueryAsync(db => db.Picks.Where(p => p.OrderNumber == number).Select(p => p.Id).SingleAsync());

    private async Task<string> RefusedAsync(string date, string load)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = date, ["load"] = load });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);

        return answer.Body!["detail"]!.GetValue<string>();
    }
}
