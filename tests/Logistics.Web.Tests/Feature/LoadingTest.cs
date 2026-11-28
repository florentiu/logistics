using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Loading;
using Logistics.Domain.Settings;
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
/// depozit. Și ce arată pagina pentru fiecare încărcătură, iar încărcarea 3D pentru o mașină: duba,
/// cu coletele comenzilor.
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

        var page = await browser.GetJsonAsync("/api/loads"); // implicit: ultimul plan confirmat
        Assert.Equal(("2026-11-18", RomanianClock.At(new DateTime(2026, 11, 18, 16, 30, 0))), (page["date"]!.GetValue<string>(), page["confirmedAt"]!.GetValue<DateTimeOffset>()));
        Assert.Equal(plate, Load(page, Trip)["title"]!.GetValue<string>());
        Assert.Equal("Platformă curierat", Load(page, "platforma")["title"]!.GetValue<string>());
        Assert.Equal([second, first], Load(page, Trip)["rows"]!.AsArray().Select(o => o!["number"]!.GetValue<string>())); // ultima oprire intră prima

        Assert.Equal($"{plate}: 2 comenzi nu sunt culese ({second}, {first}). Culege-le întâi.", await RefusedAsync("2026-11-18", Trip));

        foreach (var number in new[] { first, second })
        {
            var id = await PickIdAsync(number);
            Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick")).Status);
        }
        Assert.Equal(LoadStatus.Ready, (await LoadsAsync()).Single(l => l.Key == Trip).Status); // gata de încărcare
        Assert.Equal(("ready", "Gata de încărcare"), State(await browser.GetJsonAsync("/api/loads?date=2026-11-18"), Trip));

        var loaded = (await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = "2026-11-18", ["load"] = Trip })).Body!["load"]!;
        Assert.Equal((Trip, plate, "loaded", 2), (loaded["key"]!.GetValue<string>(), loaded["title"]!.GetValue<string>(), loaded["status"]!.GetValue<string>(), loaded["orders"]!.GetValue<int>()));
        await RefusedAsync("2026-11-18", Trip); // deja încărcată

        string[] trip = [first, second];
        Assert.Equal("""[{"status":"loaded"},{"status":"loaded"}]""", (await database.RowsAsync(db => db.Picks.Where(p => trip.Contains(p.OrderNumber)).Select(p => new { p.Status }))).ToJsonString());
        Assert.Equal(0, await database.QueryAsync(db => db.Stock.CountAsync(s => s.Location == "EXPEDIERE"))); // marfa a ieșit din depozit
        Assert.Equal(1, await database.QueryAsync(db => db.Loads.CountAsync(l => l.PlanDate == Day && l.Title == plate && l.UserName == "Ana Test")));
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(h => h.Action == "load.done" && h.Subject == plate)));
        Assert.Equal(1, (await LoadsAsync()).Count(l => l.Status == LoadStatus.Loaded));
        Assert.Equal(1, (await browser.GetJsonAsync("/api/loads"))["loads"]!.AsArray().Count(l => l!["status"]!.GetValue<string>() == "loaded")); // 1 din 2 încărcate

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
        var unconfirmed = await browser.GetJsonAsync("/api/loads?date=2026-11-17"); // planul din 17.11 nu e confirmat
        Assert.Equal("2026-11-17", unconfirmed["date"]!.GetValue<string>());
        Assert.Null(unconfirmed["confirmedAt"]);
        Assert.Empty(unconfirmed["loads"]!.AsArray());
    }

    [Fact]
    public async Task EachLoadShowsItsOrdersInLoadingOrderAndWhatIsLeftToPick()
    {
        await DriverAsync("Ion Pop");
        var page = await browser.GetJsonAsync("/api/loads?date=2026-11-18");
        Assert.Equal("2026-11-18", page["date"]!.GetValue<string>());
        Assert.Equal(2, page["loads"]!.AsArray().Count);
        var trip = Load(page, Trip);
        Assert.Equal((plate, true, "Ion Pop", 2), (trip["title"]!.GetValue<string>(), trip["fleet"]!.GetValue<bool>(), trip["driver"]!.GetValue<string>(), trip["orders"]!.GetValue<int>()));
        Assert.True(trip["parcels"]!.GetValue<int>() > 0);
        Assert.Equal(("picking", "2 comenzi de cules"), State(page, Trip)); // „Confirmă încărcarea” nu merge încă
        Assert.Equal("warning", trip["tone"]!.GetValue<string>());
        var row = trip["rows"]![0]!;
        Assert.Equal((second, 2), (row["number"]!.GetValue<string>(), row["stop"]!.GetValue<int>())); // întâi în mașină: oprirea 2

        var carrierLoad = Load(page, "platforma");
        Assert.Equal((false, 1, 3), (carrierLoad["fleet"]!.GetValue<bool>(), carrierLoad["orders"]!.GetValue<int>(), carrierLoad["parcels"]!.GetValue<int>())); // transportator
        Assert.Null(carrierLoad["vehicleId"]);

        // culese: gata; încărcate: cine și când
        foreach (var number in new[] { first, second })
        {
            var id = await PickIdAsync(number);
            await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick");
        }
        var readyPage = await browser.GetJsonAsync("/api/loads");
        Assert.Equal(("ready", "accent"), (State(readyPage, Trip).Status, Load(readyPage, Trip)["tone"]!.GetValue<string>())); // gata nu înseamnă încărcată
        Assert.Null(Load(readyPage, Trip)["loaded"]);
        await browser.JsonAsync(HttpMethod.Post, "/api/loads/load", new JsonObject { ["date"] = "2026-11-18", ["load"] = Trip });
        var gone = Load(await browser.GetJsonAsync("/api/loads"), Trip);
        Assert.Equal(("loaded", RomanianClock.At(new DateTime(2026, 11, 18, 17, 0, 0)), "Ana Test"), (gone["status"]!.GetValue<string>(), gone["loaded"]!["at"]!.GetValue<DateTimeOffset>(), gone["loaded"]!["by"]!.GetValue<string>()));

        // fără șofer: mașina proprie; fără niciun plan confirmat: nimic de încărcat
        await DriverAsync(null);
        Assert.Null(Load(await browser.GetJsonAsync("/api/loads"), Trip)["driver"]);
        await database.ChangeAsync(async db =>
        {
            await db.Loads.ExecuteDeleteAsync();
            await db.PlanItems.ExecuteDeleteAsync();
            await db.Plans.ExecuteDeleteAsync();
        });
        var none = await browser.GetJsonAsync("/api/loads");
        Assert.Null(none["date"]); // niciun plan confirmat încă
        Assert.Empty(none["loads"]!.AsArray());
    }

    [Fact]
    public async Task OnlyTheTripsOfTheFleetHaveAVehicleToLoad()
    {
        var list = await browser.GetJsonAsync("/api/loads");
        Assert.Equal(vehicle, Load(list, Trip)["vehicleId"]!.GetValue<string>());
        Assert.Null(Load(list, "platforma")["vehicleId"]); // transportatorii nu au mașina lor
    }

    [Fact]
    public async Task TheLoadOfAVehicleIsDrawnWithItsParcels()
    {
        var page = await browser.GetJsonAsync($"/api/loads/vehicles/{vehicle}?date=2026-11-18");
        Assert.Equal(plate, page["title"]!.GetValue<string>());

        // mașinile planului, ca în Încărcare, cu cât din volum ocupă fiecare încărcătură și fiecare comandă
        var load = (await LoadsAsync()).Single(l => l.Key == Trip);
        var trip = Load(page["plan"]!, Trip);
        Assert.Equal("2026-11-18", page["plan"]!["date"]!.GetValue<string>());
        Assert.True(load.Fill > 0);
        Assert.Equal(load.Fill, trip["fill"]!.GetValue<double>(), 9);
        Assert.Equal(0, Load(page["plan"]!, "platforma")["fill"]!.GetValue<double>()); // transportatorul n-are volumul lui
        Assert.Equal(load.Orders.Select(o => o.Order.M3), trip["rows"]!.AsArray().Select(r => r!["m3"]!.GetValue<double>()));

        // ce se desenează: duba cu spațiul ei, firma de pe ea și coletele comenzilor, în ordinea încărcării
        var scene = page["scene"]!;
        var cargo = await database.QueryAsync(db => db.Vehicles.Where(v => v.Id == vehicle).Select(v => new { v.CargoL, v.CargoW, v.CargoH }).SingleAsync());
        Assert.Equal((cargo.CargoL, cargo.CargoW, cargo.CargoH), Size(scene["vehicle"]!["cargo"]!));
        Assert.Equal(await CompanyAsync(), scene["company"]!.GetValue<string>());
        Assert.Equal<(string, int)>([(second, 2), (first, 1)], scene["orders"]!.AsArray().Select(o => (o!["number"]!.GetValue<string>(), o["stop"]!.GetValue<int>())));
        Assert.Equal(
            load.Orders.Select(o => o.Order.Packages.Select(p => (p.L, p.W, p.H))),
            scene["orders"]!.AsArray().Select(o => o!["parcels"]!.AsArray().Select(p => Size(p!))));

        // fără zi: planul care se încarcă acum
        Assert.Equal("2026-11-18", (await browser.GetJsonAsync($"/api/loads/vehicles/{vehicle}"))["plan"]!["date"]!.GetValue<string>());
    }

    [Fact]
    public async Task AVehicleWithoutALoadHasNothingToDraw()
    {
        // o mașină a flotei care n-are cursă: numărul ei și lista mașinilor, fără dubă
        var idle = await database.QueryAsync(db => db.Vehicles.Where(v => v.Id != vehicle).OrderBy(v => v.Sort).Select(v => new { v.Id, v.Plate }).FirstAsync());
        var free = await browser.GetJsonAsync($"/api/loads/vehicles/{idle.Id}?date=2026-11-18");
        Assert.Equal(idle.Plate, free["title"]!.GetValue<string>());
        Assert.Equal(2, free["plan"]!["loads"]!.AsArray().Count);
        Assert.Null(free["scene"]);

        var unconfirmed = await browser.GetJsonAsync($"/api/loads/vehicles/{vehicle}?date=2026-11-17");
        Assert.Empty(unconfirmed["plan"]!["loads"]!.AsArray());
        Assert.Null(unconfirmed["scene"]);

        // scoasă din flotă: încărcătura rămâne, dar fără dimensiunile ei duba nu se poate desena
        await database.ChangeAsync(db => db.Vehicles.Where(v => v.Id == vehicle).ExecuteDeleteAsync());
        var removed = await browser.GetJsonAsync($"/api/loads/vehicles/{vehicle}?date=2026-11-18");
        Assert.Equal($"Mașina {vehicle}", removed["title"]!.GetValue<string>());
        Assert.Equal(2, Load(removed["plan"]!, Trip)["orders"]!.GetValue<int>());
        Assert.Null(removed["scene"]);

        var unknown = await browser.JsonAsync(HttpMethod.Get, "/api/loads/vehicles/nu-exista?date=2026-11-18");
        Assert.Equal((HttpStatusCode.NotFound, "Mașina nu e în flotă."), (unknown.Status, unknown.Body!["detail"]!.GetValue<string>()));
    }

    private static (int L, int W, int H) Size(JsonNode size) => (size["l"]!.GetValue<int>(), size["w"]!.GetValue<int>(), size["h"]!.GetValue<int>());

    private async Task<string> CompanyAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();

        return (await scope.ServiceProvider.GetRequiredService<SettingsStore>().LoadAsync()).Company.Name;
    }

    private async Task<IReadOnlyList<Load>> LoadsAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<LoadingService>().LoadsAsync(new DateOnly(2026, 11, 18));
    }

    private static JsonNode Load(JsonNode loads, string key) => loads["loads"]!.AsArray().Single(l => l!["key"]!.GetValue<string>() == key)!;

    /// <summary>Starea unei încărcături: cheia și ce scrie (cu câte comenzi mai sunt de cules).</summary>
    private static (string Status, string Title) State(JsonNode loads, string key) =>
        (Load(loads, key)["status"]!.GetValue<string>(), Load(loads, key)["statusTitle"]!.GetValue<string>());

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
