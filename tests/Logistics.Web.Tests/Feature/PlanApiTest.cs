using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Planning;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// API-ul planului, al drumurilor și ce e de rezolvat în plan, prin HTTP, pe datele fixe ale
/// testelor (ceasul la 18.11.2026, 17:00); dispecerul planifică.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class PlanApiTest(TestDatabase database) : IAsyncLifetime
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
    public async Task PlanWithMoves()
    {
        var moves = await InMemoryDomain.MoveLikeFixture(new DbDomain(database.Context).Service());
        using var browser = await LoginAsync("admin@example.com");

        var plan = await browser.JsonAsync(HttpMethod.Get, "/api/plan");

        Assert.Equal(HttpStatusCode.OK, plan.Status);
        Assert.Equal(moves.Count, plan.Body!["movesCount"]!.GetValue<int>());
        Snapshot.Matches("plan-cu-mutari", plan.Body);
    }

    [Fact]
    public async Task PlanWithoutMoves()
    {
        await InMemoryDomain.MoveLikeFixture(new DbDomain(database.Context).Service());
        using var browser = await LoginAsync("admin@example.com");

        var plan = await browser.JsonAsync(HttpMethod.Delete, "/api/plan/moves");

        Assert.Equal(HttpStatusCode.OK, plan.Status);
        Snapshot.Matches("plan-fara-mutari", plan.Body!);
    }

    [Fact]
    public async Task PlanApi()
    {
        using var browser = await LoginAsync("admin@example.com");

        var plan = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!.AsObject();
        foreach (var key in new[] { "planDate", "window", "settings", "fleet", "zones", "confirmedAt", "movesCount", "depot", "orders", "vehicles", "totals", "byZone", "distances", "tomorrow" })
        {
            Assert.True(plan.ContainsKey(key), key);
        }
        Assert.Equal(["neplanificat", "flota", "platforma", "curier"], plan["totals"]!.AsObject().Select(t => t.Key));
        Assert.Equal("estimate", plan["distances"]!.GetValue<string>()); // serverul de rutare nu răspunde în teste

        var order = plan["orders"]![0]!["id"]!.GetValue<string>();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(order), ["target"] = "nicaieri" })).Status);
        var moved = (await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(order), ["target"] = "curier" })).Body!;
        Assert.Equal(1, moved["movesCount"]!.GetValue<int>());
        Assert.Equal("curier", moved["orders"]!.AsArray().Single(o => o!["id"]!.GetValue<string>() == order)!["method"]!.GetValue<string>());
        Assert.Equal(0, (await browser.JsonAsync(HttpMethod.Delete, "/api/plan/moves")).Body!["movesCount"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = order, ["target"] = "curier" })).Status); // o listă, nu un text
        Assert.Equal(1, (await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(order), ["target"] = "curier" })).Body!["movesCount"]!.GetValue<int>());
        Assert.Equal(0, (await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(order), ["target"] = "" })).Body!["movesCount"]!.GetValue<int>()); // „” = înapoi la propunere

        var confirmed = await browser.JsonAsync(HttpMethod.Post, "/api/plan/confirm");
        if (plan["totals"]!["neplanificat"]!["count"]!.GetValue<int>() > 0)
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, confirmed.Status);
            Assert.StartsWith("Mai ai ", confirmed.Body!["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        }
        else
        {
            Assert.NotNull(confirmed.Body!["confirmedAt"]);
        }
    }

    [Fact]
    public async Task UnplannedOrdersCanBeMovedAndThePlanConfirmed()
    {
        using var browser = await LoginAsync("dispecer@example.com"); // dispecerul planifică

        var open = await UnplannedAsync(browser);
        Assert.NotEmpty(open);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray([.. open.Select(n => (JsonNode?)n)]), ["target"] = "curier" })).Status);
        var confirmed = await browser.JsonAsync(HttpMethod.Post, "/api/plan/confirm");

        Assert.Equal(HttpStatusCode.OK, confirmed.Status);
        Assert.Equal("2026-11-18 17:00:00", confirmed.Body!["confirmedAt"]!.GetValue<string>()[..19].Replace('T', ' '));
        var day = new DateOnly(2026, 11, 18);
        Assert.Equal(1, await database.QueryAsync(db => db.Plans.CountAsync(row => row.PlanDate == day)));
        // în istoric, pe numele dispecerului (după ea, Expedierile își trec și ele expedierile create)
        Assert.Equal("Ana Test", await database.QueryAsync(db => db.History
            .Where(entry => entry.Action == "plan.confirmed" && entry.Subject == "2026-11-18")
            .Select(entry => entry.UserName)
            .SingleAsync()));
    }

    [Fact]
    public async Task AnotherDayShowsItsConfirmedPlan()
    {
        // planul din 17.11, confirmat seara: o cursă a primei mașini (opririle 2, apoi 1 în ordinea din bază) și o comandă prin platformă
        var start = RomanianClock.At(new DateTime(2026, 11, 17, 0, 0, 0));
        var numbers = await database.QueryAsync(db => db.Orders.Where(o => o.ReceivedAt >= start).OrderBy(o => o.ReceivedAt).Take(3).Select(o => o.Number).ToArrayAsync());
        var vehicle = await database.QueryAsync(db => db.Vehicles.OrderBy(v => v.Sort).Select(v => v.Id).FirstAsync());
        var day = new DateOnly(2026, 11, 17);
        await database.ChangeAsync(db =>
        {
            db.Plans.Add(new PlanRow { PlanDate = day, ConfirmedAt = RomanianClock.At(new DateTime(2026, 11, 17, 18, 40, 0)) });
            db.PlanItems.AddRange(
                new PlanItemRow { PlanDate = day, Position = 1, OrderNumber = numbers[0], Method = "flota", VehicleId = vehicle, Stop = 2, Reason = "Comandă mare" },
                new PlanItemRow { PlanDate = day, Position = 2, OrderNumber = numbers[1], Method = "flota", VehicleId = vehicle, Stop = 1, Reason = "Mutată manual" },
                new PlanItemRow { PlanDate = day, Position = 3, OrderNumber = numbers[2], Method = "platforma", Reason = "Comandă mică" });

            return Task.CompletedTask;
        });
        using var browser = await LoginAsync("dispecer@example.com");

        var answer = await browser.JsonAsync(HttpMethod.Get, "/api/plan?date=2026-11-17");
        Assert.Equal(HttpStatusCode.OK, answer.Status);
        var plan = answer.Body!;
        Assert.Equal("2026-11-17", plan["planDate"]!.GetValue<string>());
        Assert.Equal("2026-11-17 18:40:00", plan["confirmedAt"]!.GetValue<string>()[..19].Replace('T', ' '));
        Assert.Equal((0, 0), (plan["movesCount"]!.GetValue<int>(), plan["tomorrow"]!.AsArray().Count));
        Assert.Equal(numbers, plan["orders"]!.AsArray().Select(o => o!["id"]!.GetValue<string>())); // doar comenzile planului, în ordinea lui
        Assert.Equal(["flota", "flota", "platforma"], plan["orders"]!.AsArray().Select(o => o!["method"]!.GetValue<string>()));
        Assert.Equal("Mutată manual", plan["orders"]![1]!["reason"]!.GetValue<string>());

        var trip = plan["vehicles"]!.AsArray().Single(v => v!["id"]!.GetValue<string>() == vehicle)!;
        Assert.Equal([numbers[1], numbers[0]], trip["orders"]!.AsArray().Select(o => o!["id"]!.GetValue<string>())); // în ordinea opririlor confirmate
        Assert.Equal([1, 2], trip["orders"]!.AsArray().Select(o => o!["stop"]!.GetValue<int>()));
        Assert.True(trip["km"]!.GetValue<int>() > 0);
        Assert.All(plan["vehicles"]!.AsArray().Where(v => v!["id"]!.GetValue<string>() != vehicle), v => Assert.Empty(v!["orders"]!.AsArray()));

        // azi (cu ziua în adresă sau fără): planul în lucru; o zi neconfirmată: nimic
        Assert.Equal("2026-11-18", (await browser.JsonAsync(HttpMethod.Get, "/api/plan?date=2026-11-18")).Body!["planDate"]!.GetValue<string>());
        var missing = await browser.JsonAsync(HttpMethod.Get, "/api/plan?date=2026-11-16");
        Assert.Equal(HttpStatusCode.NotFound, missing.Status);
        Assert.Equal("Planul din 16.11.2026 nu e confirmat.", missing.Body!["detail"]!.GetValue<string>());
    }

    [Fact]
    public async Task UnplannedOrdersAreForTodayAndBecomeCriticalNearTheDeadline()
    {
        using var browser = await LoginAsync("dispecer@example.com");
        var open = (await UnplannedAsync(browser)).Count;
        Assert.True(open > 0, "datele fixe au comenzi neplanificate la 17:00");

        var item = await ItemAsync(browser, "planning.unplanned");
        Assert.Equal(
            ("warning", open == 1 ? "O comandă neplanificată" : $"{open} comenzi neplanificate", "Planul de azi se confirmă până la 19:00.", "planning"),
            (Text(item, "severity"), Text(item, "title"), Text(item, "detail"), Text(item, "url")));
        Assert.Null(await ItemAsync(browser, "planning.deadline")); // mai sunt două ore

        app.Clock.Advance(TimeSpan.FromMinutes(90)); // 18:30
        Assert.Equal("critical", Text(await ItemAsync(browser, "planning.unplanned"), "severity"));
        var deadline = await ItemAsync(browser, "planning.deadline");
        Assert.Equal(("critical", "Mai sunt 30 min."), (Text(deadline, "severity"), Text(deadline, "detail")));

        app.Clock.Advance(TimeSpan.FromMinutes(60)); // 19:30
        deadline = await ItemAsync(browser, "planning.deadline");
        Assert.Equal(("Planul de azi nu e confirmat", "Termenul a fost la 19:00."), (Text(deadline, "title"), Text(deadline, "detail")));
    }

    [Fact]
    public async Task AConfirmedPlanHasNothingLeft()
    {
        using var browser = await LoginAsync("dispecer@example.com");
        var open = await UnplannedAsync(browser);
        await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray([.. open.Select(n => (JsonNode?)n)]), ["target"] = "curier" });
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/plan/confirm")).Status);

        var keys = (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().Select(i => i!["key"]!.GetValue<string>());
        Assert.DoesNotContain(keys, k => k.StartsWith("planning.", StringComparison.Ordinal));

        // aproape de termen (18:30) și după el (19:30): confirmat, deci tot nimic
        foreach (var minutes in new[] { 90, 60 })
        {
            app.Clock.Advance(TimeSpan.FromMinutes(minutes));
            keys = (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().Select(i => i!["key"]!.GetValue<string>());
            Assert.DoesNotContain(keys, k => k.StartsWith("planning.", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task RoutesApi()
    {
        using var browser = await LoginAsync("admin@example.com");

        foreach (var wrong in new[] { "gresit", "26.1,44.4", "26.1,44.4;" + string.Join(";", Enumerable.Repeat("25.6,45.6", 100)) })
        {
            var refused = await browser.JsonAsync(HttpMethod.Get, "/api/routes?p=" + Uri.EscapeDataString(wrong));
            Assert.Equal(HttpStatusCode.BadRequest, refused.Status);
            Assert.Equal("Parametrul p: lng,lat;lng,lat;… (2–100 puncte).", refused.Body!["detail"]!.GetValue<string>());
        }

        var down = await browser.JsonAsync(HttpMethod.Get, "/api/routes?p=" + Uri.EscapeDataString("26.1,44.4;25.6,45.6"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.Status); // serverul de rutare e oprit în teste
        Assert.Equal("Serverul de rutare nu răspunde.", down.Body!["detail"]!.GetValue<string>());
    }

    [Fact]
    public async Task ACachedRouteIsServedWithoutTheServer()
    {
        // drumul dintre două puncte, deja aflat (cache-ul din bază), se dă și fără server
        var key = Logistics.Infrastructure.Routing.OsrmRoads.RouteKey("26.10000,44.40000;25.60000,45.60000");
        await database.ChangeAsync(db =>
        {
            db.RoadRoutes.Add(new RoadRouteRow
            {
                RouteKey = key,
                Km = 171.5,
                Minutes = 160,
                Geometry = "[[44.4,26.1],[45.6,25.6]]",
                CreatedAt = RomanianClock.At(new DateTime(2026, 11, 18, 10, 0, 0)),
            });

            return Task.CompletedTask;
        });
        using var browser = await LoginAsync("admin@example.com");

        var route = await browser.JsonAsync(HttpMethod.Get, "/api/routes?p=" + Uri.EscapeDataString("26.1,44.4;25.6,45.6"));
        Assert.Equal(HttpStatusCode.OK, route.Status);
        Assert.Equal("""{"coords":[[44.4,26.1],[45.6,25.6]],"km":171.5,"minutes":160}""", route.Text);
    }

    private async Task<TestBrowser> LoginAsync(string email)
    {
        var browser = app.Browser();
        await browser.LoginAsync(email);

        return browser;
    }

    private static async Task<List<string>> UnplannedAsync(TestBrowser browser) =>
    [
        .. (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!["orders"]!.AsArray()
            .Where(o => o!["method"]!.GetValue<string>() == "neplanificat")
            .Select(o => o!["id"]!.GetValue<string>()),
    ];

    private static async Task<JsonNode?> ItemAsync(TestBrowser browser, string key) =>
        (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().FirstOrDefault(i => i!["key"]!.GetValue<string>() == key);

    private static string Text(JsonNode? item, string field) => item![field]!.GetValue<string>();
}
