using System.Net;
using System.Text.Json.Nodes;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Expedierile prin HTTP: confirmarea planului face expedierile (și umple meniul stărilor), iar
/// AWB-ul și stările trec doar pe drumurile permise. Și lista paginii Expedieri (<c>GET /api/shipments</c>):
/// rândurile, filtrele și ce se poate face cu fiecare.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ShipmentsTest(TestDatabase database) : IAsyncLifetime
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
    public async Task ConfirmingThePlanMakesTheShipments()
    {
        Assert.Equal(0, await database.QueryAsync(db => db.Shipments.CountAsync()));
        Assert.Equal(0, (await browser.GetJsonAsync("/api/shipments"))["total"]!.GetValue<int>());

        var couriers = await ConfirmPlanAsync(browser);

        Assert.True(couriers > 0);
        Assert.Equal(couriers, await database.QueryAsync(db => db.Shipments.CountAsync(s => s.Status == "ready")));
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(h => h.Action == "shipment.created")));

        // meniul stărilor: toate, câte sunt de expediat, niciuna cu AWB
        var list = await browser.GetJsonAsync("/api/shipments");
        Assert.Equal((couriers, couriers), (list["total"]!.GetValue<int>(), list["found"]!.GetValue<int>()));
        Assert.Equal(("De expediat", couriers), Status(list, "ready"));
        Assert.Equal(("AWB generat", 0), Status(list, "booked"));
        Assert.Equal(("Predate", 0), Status(list, "handed_over")); // în meniu, la plural
        var inTransit = await browser.GetJsonAsync("/api/shipments?status=in_transit");
        Assert.Equal(("in_transit", 0), (inTransit["status"]!.GetValue<string>(), inTransit["shipments"]!.AsArray().Count));
    }

    [Fact]
    public async Task AwbAndStatusFollowTheAllowedPaths()
    {
        await ConfirmPlanAsync(browser);
        var first = await database.QueryAsync(db => db.Shipments.OrderBy(s => s.Id).Select(s => new { s.Id, s.OrderNumber }).FirstAsync());
        var (id, order) = (first.Id, first.OrderNumber);

        Assert.Equal("Din „De expediat” nu se poate trece în „Livrată”.", await RefusedAsync(HttpMethod.Post, $"/api/shipments/{id}/status", new JsonObject { ["status"] = "delivered" }));
        await RefusedAsync(HttpMethod.Put, $"/api/shipments/{id}/awb", new JsonObject { ["awb"] = "x" });
        var booked = (await browser.JsonAsync(HttpMethod.Put, $"/api/shipments/{id}/awb", new JsonObject { ["awb"] = "gls-123456" })).Body!["shipment"]!;
        Assert.Equal(("booked", "GLS-123456"), (booked["status"]!.GetValue<string>(), booked["awb"]!.GetValue<string>()));
        var issue = (await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/status", new JsonObject { ["status"] = "issue", ["note"] = "Adresă greșită" })).Body!["shipment"]!;
        Assert.Equal("issue", issue["status"]!.GetValue<string>());
        Assert.Equal("Stare necunoscută.", await RefusedAsync(HttpMethod.Post, $"/api/shipments/{id}/status", new JsonObject { ["status"] = "nimic" }));
        await RefusedAsync(HttpMethod.Put, "/api/shipments/999999/awb", new JsonObject { ["awb"] = "GLS-1" });

        var events = (await browser.JsonAsync(HttpMethod.Get, $"/api/shipments/{id}/events")).Body!["events"]!.AsArray();
        Assert.Equal(["De expediat", "AWB generat", "Problemă"], events.Select(e => e!["status"]!.GetValue<string>()));
        Assert.Equal("Adresă greșită", events[2]!["note"]!.GetValue<string>());
        Assert.Equal(["plan", "manual", "manual"], events.Select(e => e!["source"]!.GetValue<string>())); // din plan, apoi de mână

        var issue2 = Row(await browser.GetJsonAsync("/api/shipments?status=issue"), order);
        Assert.Equal(("GLS-123456", "issue", "Problemă", "danger"), (issue2["awb"]!.GetValue<string>(), issue2["status"]!["value"]!.GetValue<string>(), issue2["status"]!["title"]!.GetValue<string>(), issue2["status"]!["tone"]!.GetValue<string>()));

        Assert.Equal(
            """[{"action":"shipment.booked","user_name":"Ana Test"},{"action":"shipment.status","user_name":"Ana Test"}]""",
            (await database.RowsAsync(db => db.History.Where(h => h.Subject == order).OrderBy(h => h.Id).Select(h => new { h.Action, h.UserName }))).ToJsonString());

        // „De rezolvat”: problema, cu nota ei
        var problem = (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().Single(i => i!["key"]!.GetValue<string>() == "shipping.issue")!;
        Assert.Equal(("critical", "O expediere cu problemă", $"Ultima: Adresă greșită ({order})."), (problem["severity"]!.GetValue<string>(), problem["title"]!.GetValue<string>(), problem["detail"]!.GetValue<string>()));

        // și în căutare, după AWB
        var hit = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=gls-123")).Body!["groups"]!.AsArray().Single(g => g!["title"]!.GetValue<string>() == "Expedieri")!["hits"]![0]!;
        Assert.Equal(("GLS-123456", "shipments?q=GLS-123456", "Problemă"), (hit["title"]!.GetValue<string>(), hit["url"]!.GetValue<string>(), hit["hint"]!.GetValue<string>()));
    }

    [Fact]
    public async Task TheListShowsEachShipmentAndWhatCanBeDoneWithIt()
    {
        await ConfirmPlanAsync(browser);
        var first = await database.QueryAsync(db => db.Shipments
            .Join(db.Orders, s => s.OrderNumber, o => o.Number, (s, o) => new { s.Id, s.OrderNumber, s.CarrierId, o.Client, o.City, o.County, s.Parcels, s.UpdatedAt })
            .OrderByDescending(r => r.UpdatedAt).ThenByDescending(r => r.Id)
            .FirstAsync());
        var (id, order, carrierId) = (first.Id, first.OrderNumber, first.CarrierId);
        var total = await database.QueryAsync(db => db.Shipments.CountAsync());

        var list = await browser.GetJsonAsync("/api/shipments");
        Assert.Equal((total, 1, 50), (list["found"]!.GetValue<int>(), list["page"]!.GetValue<int>(), list["perPage"]!.GetValue<int>()));
        Assert.Null(list["status"]);
        Assert.False(list["tracking"]!.GetValue<bool>()); // niciun transportator cu integrare
        Assert.Contains(list["carriers"]!.AsArray(), c => c!["value"]!.GetValue<string>() == carrierId);
        var row = Row(list, order);
        Assert.Equal(id, row["id"]!.GetValue<long>());
        Assert.Equal((first.Client, $"{first.City}, {first.County}", first.Parcels), (row["client"]!.GetValue<string>(), row["place"]!.GetValue<string>(), row["parcels"]!.GetValue<int>()));
        Assert.Equal(carrierId, row["carrier"]!["id"]!.GetValue<string>());
        Assert.StartsWith("carrier-", row["carrier"]!["color"]!.GetValue<string>(), StringComparison.Ordinal); // culoarea din temă
        Assert.Null(row["awb"]);
        Assert.Equal(("ready", "De expediat", ""), (row["status"]!["value"]!.GetValue<string>(), row["status"]!["title"]!.GetValue<string>(), row["status"]!["tone"]!.GetValue<string>()));
        Assert.Equal("awb", row["action"]!.GetValue<string>()); // AWB-ul de mână
        Assert.Null(row["pending"]);
        Assert.Equal(["cancelled"], Next(row)); // AWB-ul nu se pune din meniu
        Assert.Equal(("Anulată", "Anulată"), (row["next"]![0]!["label"]!.GetValue<string>(), row["next"]![0]!["title"]!.GetValue<string>()));
        Assert.Equal(DateTimeOffset.Parse("2026-11-18T17:00:00+02:00", System.Globalization.CultureInfo.InvariantCulture), row["updatedAt"]!.GetValue<DateTimeOffset>());

        // cu AWB: anularea lui duce înapoi la „De expediat”; eticheta, doar cu integrare
        await browser.JsonAsync(HttpMethod.Put, $"/api/shipments/{id}/awb", new JsonObject { ["awb"] = "GLS-123456" });
        var booked = Row(await browser.GetJsonAsync("/api/shipments?status=booked"), order);
        Assert.Equal(("GLS-123456", "accent"), (booked["awb"]!.GetValue<string>(), booked["status"]!["tone"]!.GetValue<string>()));
        Assert.Null(booked["action"]);
        var cancel = booked["next"]!.AsArray().Single(n => n!["value"]!.GetValue<string>() == "ready")!;
        Assert.Equal(("Anulează AWB-ul", "De expediat (AWB anulat)"), (cancel["label"]!.GetValue<string>(), cancel["title"]!.GetValue<string>()));

        // filtrele: căutarea (comanda, clientul, AWB-ul), starea, transportatorul; unul necunoscut e ca lipsă
        Assert.Equal([order], Orders(await browser.GetJsonAsync("/api/shipments?q=gls-123")));
        var bookedList = await browser.GetJsonAsync("/api/shipments?status=booked");
        Assert.Equal(("booked", 1, total), (bookedList["status"]!.GetValue<string>(), bookedList["found"]!.GetValue<int>(), bookedList["total"]!.GetValue<int>()));
        Assert.Equal(await database.QueryAsync(db => db.Shipments.CountAsync(s => s.CarrierId == carrierId)), (await browser.GetJsonAsync($"/api/shipments?carrier={carrierId}"))["found"]!.GetValue<int>());
        Assert.Equal(total, (await browser.GetJsonAsync("/api/shipments?carrier=nimeni"))["found"]!.GetValue<int>());
        var unknown = await browser.GetJsonAsync("/api/shipments?status=nimic&page=99");
        Assert.Equal((total, 1), (unknown["found"]!.GetValue<int>(), unknown["page"]!.GetValue<int>())); // după ultima pagină: ultima
        Assert.Null(unknown["status"]);

        // o comandă ștearsă: fără client și localitate; o stare necunoscută e „Anulată”
        await database.ChangeAsync(db => db.Orders.Where(o => o.Number == order).ExecuteDeleteAsync());
        await database.ChangeAsync(db => db.Shipments.Where(s => s.Id == id).ExecuteUpdateAsync(set => set.SetProperty(s => s.Status, "pierduta")));
        var orphan = Row(await browser.GetJsonAsync("/api/shipments"), order);
        Assert.Null(orphan["client"]);
        Assert.Null(orphan["place"]);
        Assert.Equal("Anulată", orphan["status"]!["title"]!.GetValue<string>());
    }

    [Fact]
    public async Task WithoutAnAccountTheListIs401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/shipments")).Status);
    }

    private static List<string> Orders(JsonNode list) => [.. list["shipments"]!.AsArray().Select(s => s!["orderNumber"]!.GetValue<string>())];

    private static JsonNode Row(JsonNode list, string order) =>
        list["shipments"]!.AsArray().Single(s => s!["orderNumber"]!.GetValue<string>() == order)!;

    private static List<string> Next(JsonNode row) => [.. row["next"]!.AsArray().Select(n => n!["value"]!.GetValue<string>())];

    /// <summary>Starea din meniul stărilor: numele (la plural) și câte expedieri are.</summary>
    private static (string Title, int Count) Status(JsonNode list, string value)
    {
        var status = list["statuses"]!.AsArray().Single(s => s!["value"]!.GetValue<string>() == value)!;

        return (status["title"]!.GetValue<string>(), status["count"]!.GetValue<int>());
    }

    /// <summary>Neplanificatele la curier, apoi confirmă; întoarce câte comenzi pleacă prin transportatori.</summary>
    internal static async Task<int> ConfirmPlanAsync(TestBrowser browser)
    {
        var open = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!["orders"]!.AsArray()
            .Where(o => o!["method"]!.GetValue<string>() == "neplanificat").Select(o => (JsonNode?)o!["id"]!.GetValue<string>()).ToArray();
        if (open.Length > 0)
        {
            Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(open), ["target"] = "curier" })).Status);
        }
        var confirmed = await browser.JsonAsync(HttpMethod.Post, "/api/plan/confirm");
        Assert.True(confirmed.Status == HttpStatusCode.OK, confirmed.Text);

        return confirmed.Body!["orders"]!.AsArray().Count(o => o!["method"]!.GetValue<string>() is not ("flota" or "neplanificat"));
    }

    private async Task<string> RefusedAsync(HttpMethod method, string path, JsonNode? body)
    {
        var answer = await browser.JsonAsync(method, path, body);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);

        return answer.Body!["detail"]!.GetValue<string>();
    }
}
