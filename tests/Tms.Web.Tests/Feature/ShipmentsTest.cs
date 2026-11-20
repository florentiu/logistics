using System.Net;
using System.Text.Json.Nodes;
using Tms.Web.Modules;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Expedierile prin HTTP (din <c>tests/Feature/ShipmentsTest.php</c>): confirmarea planului face
/// expedierile, iar AWB-ul și stările trec doar pe drumurile permise. Pagina Expedieri vine cu
/// paginile.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ShipmentsTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TmsApp app = new();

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
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM shipments"));

        var couriers = await ConfirmPlanAsync(browser);

        Assert.True(couriers > 0);
        Assert.Equal(couriers, await database.ValueAsync<int>("SELECT count(*) FROM shipments WHERE status = 'ready'"));
        Assert.Equal(1, await database.ValueAsync<int>("SELECT count(*) FROM history WHERE action = 'shipment.created'"));
    }

    [Fact]
    public async Task AwbAndStatusFollowTheAllowedPaths()
    {
        await ConfirmPlanAsync(browser);
        var first = (await database.RowsAsync("SELECT id, order_number FROM shipments ORDER BY id LIMIT 1"))[0]!;
        var (id, order) = (first["id"]!.GetValue<long>(), first["order_number"]!.GetValue<string>());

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

        Assert.Equal(
            """[{"action":"shipment.booked","user_name":"Ana Test"},{"action":"shipment.status","user_name":"Ana Test"}]""",
            (await database.RowsAsync("SELECT action, user_name FROM history WHERE subject = @order ORDER BY id", new { order })).ToJsonString());

        // „De rezolvat”: problema, cu nota ei
        var problem = (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray().Single(i => i!["key"]!.GetValue<string>() == "shipping.issue")!;
        Assert.Equal(("critical", "O expediere cu problemă", $"Ultima: Adresă greșită ({order})."), (problem["severity"]!.GetValue<string>(), problem["title"]!.GetValue<string>(), problem["detail"]!.GetValue<string>()));

        // și în căutare, după AWB
        var hit = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=gls-123")).Body!["groups"]!.AsArray().Single(g => g!["title"]!.GetValue<string>() == "Expedieri")!["hits"]![0]!;
        Assert.Equal(("GLS-123456", "shipments?q=GLS-123456", "Problemă"), (hit["title"]!.GetValue<string>(), hit["url"]!.GetValue<string>(), hit["hint"]!.GetValue<string>()));
    }

    [Fact]
    public async Task WithoutTheModuleThereAreNoShipments()
    {
        await new ModuleChoice(database.Database).SaveAsync(["inbound", "warehouse", "orders", "planning", "fleet", "labels", "loading", "history"]);

        await ConfirmPlanAsync(browser);

        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM shipments")); // observatorul tace
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Post, "/api/shipments/track")).Status);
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

        return answer.Body!["error"]!.GetValue<string>();
    }
}
