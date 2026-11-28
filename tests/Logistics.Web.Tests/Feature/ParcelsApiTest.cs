using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.History;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// API-ul foilor de colete, prin HTTP: corecturile (rămân pe numele utilizatorului și se văd în
/// pagina Istoric), modulul oprit și cererile fără cont (401).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ParcelsApiTest(TestDatabase database) : IAsyncLifetime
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
    public async Task ParcelsApi()
    {
        var groups = (await browser.JsonAsync(HttpMethod.Get, "/api/parcels")).Body!["groups"]!.AsArray();
        Assert.NotEmpty(groups);
        var order = groups[0]!["orders"]![0]!["id"]!.GetValue<string>();

        var parcel = (await browser.JsonAsync(HttpMethod.Get, $"/api/parcels/{order}/1")).Body!.AsObject();
        Assert.Equal(["code", "n", "total", "fields"], parcel.Select(p => p.Key));

        var invalid = await browser.JsonAsync(HttpMethod.Put, $"/api/parcels/{order}/1", new JsonObject { ["fields"] = new JsonObject { ["date"] = "ieri" } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.Status);
        Assert.Equal("Verifică câmpurile marcate.", invalid.Body!["detail"]!.GetValue<string>());

        var saved = (await browser.JsonAsync(HttpMethod.Put, $"/api/parcels/{order}/1", new JsonObject { ["fields"] = new JsonObject { ["notes"] = "Fragil" } })).Body!;
        Assert.Equal("Fragil", Notes(saved)["value"]!.GetValue<string>());

        var reset = (await browser.JsonAsync(HttpMethod.Delete, $"/api/parcels/{order}/1")).Body!;
        Assert.Equal(Notes(reset)["auto"]!.GetValue<string>(), Notes(reset)["value"]!.GetValue<string>()); // înapoi la datele automate

        var missing = await browser.JsonAsync(HttpMethod.Get, "/api/parcels/CMD-99999/1");
        Assert.Equal(HttpStatusCode.NotFound, missing.Status);
        Assert.Equal("Coletul nu există.", missing.Body!["detail"]!.GetValue<string>());
    }

    [Fact]
    public async Task TheSheetsArePrintedFromTheApp()
    {
        var order = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!["orders"]![0]!["id"]!.GetValue<string>();
        await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(order), ["target"] = "vehicle:v2" });

        // foile comenzii: livrarea mâine (fără ?date=), codul QR duce la pagina coletului din aplicația React
        var all = (await browser.JsonAsync(HttpMethod.Get, $"/api/parcels/{order}/sheets")).Body!;
        var sheets = all["sheets"]!.AsArray();
        Assert.Equal(($"Comanda {order}", "2026-11-19"), (all["title"]!.GetValue<string>(), all["date"]!.GetValue<string>()));
        Assert.Equal($"{TestApp.FrontendOrigin}/labels/parcel/{order}/1", sheets[0]!["link"]!.GetValue<string>());
        Assert.StartsWith("<svg", sheets[0]!["qr"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal((true, 1), (sheets[0]!["transport"]!["isFleet"]!.GetValue<bool>(), sheets[0]!["transport"]!["stop"]!.GetValue<int>()));
        Assert.Equal("2026-11-20", (await browser.JsonAsync(HttpMethod.Get, $"/api/parcels/{order}/sheets?date=2026-11-20")).Body!["sheets"]![0]!["date"]!.GetValue<string>());

        // un colet și foile cursei
        var one = (await browser.JsonAsync(HttpMethod.Get, $"/api/parcels/{order}/1/sheet")).Body!;
        Assert.Equal(($"Colet {order}-01", 1), (one["title"]!.GetValue<string>(), one["sheets"]!.AsArray().Count));
        var trip = (await browser.JsonAsync(HttpMethod.Get, "/api/parcels/trips/v2/sheets")).Body!;
        Assert.StartsWith("Cursa B 02 LOG → ", trip["title"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Contains(trip["sheets"]!.AsArray(), sheet => sheet!["order"]!.GetValue<string>() == order);

        // previzualizarea: foaia cu ce s-a scris în formular, fără să se salveze
        var preview = (await browser.JsonAsync(HttpMethod.Post, $"/api/parcels/{order}/1/preview", new JsonObject { ["fields"] = new JsonObject { ["notes"] = "Fragil" } })).Body!;
        Assert.Equal(("Fragil", "notes"), (preview["notes"]!.GetValue<string>(), preview["edited"]![0]!.GetValue<string>()));
        Assert.Equal("", Notes((await browser.JsonAsync(HttpMethod.Get, $"/api/parcels/{order}/1")).Body!)["value"]!.GetValue<string>());

        // ce nu există
        Assert.Equal((HttpStatusCode.NotFound, "Comanda CMD-99999 nu există."), await ProblemAsync("/api/parcels/CMD-99999/sheets"));
        Assert.Equal((HttpStatusCode.NotFound, $"Coletul 99 al comenzii {order} nu există."), await ProblemAsync($"/api/parcels/{order}/99/sheet"));
        Assert.Equal((HttpStatusCode.NotFound, "Duba nu are cursă în planul de azi."), await ProblemAsync("/api/parcels/trips/v9/sheets"));
    }

    [Fact]
    public async Task ActionsAreKeptOnTheUserWhoDidThem()
    {
        var order = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!["orders"]![0]!["id"]!.GetValue<string>();
        await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(order), ["target"] = "vehicle:v2" });
        await browser.JsonAsync(HttpMethod.Put, $"/api/parcels/{order}/1", new JsonObject { ["fields"] = new JsonObject { ["notes"] = "Fragil" } });

        var user = await database.QueryAsync(db => db.Users.Where(account => account.Email == "dispecer@example.com").Select(account => account.Id).SingleAsync());
        Assert.Equal(
            $$$"""[{"at":"2026-11-18 17:00:00","user_id":{{{user}}},"user_name":"Ana Test","action":"plan.move","subject":"{{{order}}}"},{"at":"2026-11-18 17:00:00","user_id":{{{user}}},"user_name":"Ana Test","action":"label.corrected","subject":"{{{order}}}-01"}]""",
            (await database.RowsAsync(db => db.History.OrderBy(entry => entry.Id).Select(entry => new { entry.At, entry.UserId, entry.UserName, entry.Action, entry.Subject }))).ToJsonString());

        await database.ChangeAsync(db =>
        {
            db.History.AddRange(
                new HistoryRow { At = RomanianClock.At(new DateTime(2026, 11, 18, 17, 1, 0)), UserName = "Sistem", Action = "action.removed", Subject = "VECHE-1", Details = "{}" },
                new HistoryRow { At = RomanianClock.At(new DateTime(2026, 11, 18, 17, 2, 0)), UserName = "Sistem", Action = "plan.move", Subject = "VECHE-2", Details = "null" });

            return Task.CompletedTask;
        });

        // Istoricul (GET /api/history): cele mai noi întâi, pe ziua de azi, cu textul fiecărei acțiuni.
        // Intrările din formate vechi nu intră în numărătoare.
        var day = await HistoryAsync("/api/history");
        Assert.Equal(
            [("Foaie corectată", $"{order}-01", "Observații: — → Fragil"), ("Mutare", order, "Propunerea automată → Mașina B 02 LOG")],
            Entries(day).Select(e => (e["actionTitle"]!.GetValue<string>(), e["subject"]!.GetValue<string>(), e["description"]!.GetValue<string>())));
        Assert.All(Entries(day), e => Assert.Equal("Ana Test", e["actor"]!.GetValue<string>()));
        Assert.Equal(new DateTimeOffset(2026, 11, 18, 17, 0, 0, TimeSpan.FromHours(2)), Entries(day)[0]["at"]!.GetValue<DateTimeOffset>());
        Assert.Equal(2, day["total"]!.GetValue<int>());

        // referința (fără spațiile din jur), tipul acțiunii, filtrele care nu găsesc nimic, altă zi
        Assert.Equal([$"{order}-01"], Entries(await HistoryAsync($"/api/history?q=+{order}-01+")).Select(e => e["subject"]!.GetValue<string>()));
        Assert.Equal([order], Entries(await HistoryAsync($"/api/history?date=2026-11-18&q={order}&action=plan.move")).Select(e => e["subject"]!.GetValue<string>()));
        Assert.Equal(0, (await HistoryAsync($"/api/history?q={order}-01&action=plan.move&page=20"))["total"]!.GetValue<int>());
        Assert.Equal(0, (await HistoryAsync("/api/history?date=2026-11-17"))["total"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.JsonAsync(HttpMethod.Get, "/api/history?date=2026-02-30")).Status); // o zi care nu există
    }

    [Fact]
    public async Task WithoutAnAccountTheParcelsAre401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/parcels")).Status);
    }

    private async Task<(HttpStatusCode, string)> ProblemAsync(string path)
    {
        var answer = await browser.JsonAsync(HttpMethod.Get, path);

        return (answer.Status, answer.Body!["detail"]!.GetValue<string>());
    }

    private async Task<JsonNode> HistoryAsync(string path)
    {
        var answer = await browser.JsonAsync(HttpMethod.Get, path);
        Assert.True(answer.Status == HttpStatusCode.OK, $"{path}: {answer.Status}");

        return answer.Body!;
    }

    private static List<JsonNode> Entries(JsonNode history) => [.. history["entries"]!.AsArray().Select(e => e!)];

    private static JsonNode Notes(JsonNode parcel) =>
        parcel["fields"]!.AsArray().Single(f => f!["key"]!.GetValue<string>() == "notes")!;
}
