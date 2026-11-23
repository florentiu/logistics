using System.Net;
using System.Text.Json.Nodes;
using Logistics.Host.Tests.Support;
using Logistics.Platform.Modules;

namespace Logistics.Host.Tests.Feature;

/// <summary>
/// Expedierile prin HTTP: confirmarea planului face expedierile (și umple meniul stărilor), iar
/// AWB-ul și stările trec doar pe drumurile permise. Și pagina Expedieri: rândurile, filtrele și
/// ce se poate face cu fiecare.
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
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM shipments"));
        Assert.Contains("Nicio expediere încă.", await PageAsync("/shipments"), StringComparison.Ordinal);

        var couriers = await ConfirmPlanAsync(browser);

        Assert.True(couriers > 0);
        Assert.Equal(couriers, await database.ValueAsync<int>("SELECT count(*) FROM shipments WHERE status = 'ready'"));
        Assert.Equal(1, await database.ValueAsync<int>("SELECT count(*) FROM history WHERE action = 'shipment.created'"));

        // meniul stărilor: toate, câte sunt de expediat, niciuna cu AWB
        var page = await PageAsync("/shipments");
        Assert.Matches($"<span>Toate</span><span class=\"status-menu-count\">{couriers}</span>.*<span>De expediat</span>\\s*<span class=\"status-menu-count\">{couriers}</span>.*<span>AWB generat</span>\\s*<span class=\"status-menu-count\">0</span>", page.ReplaceLineEndings(" "));
        Assert.Contains("Nicio expediere pentru filtrele alese.", await PageAsync("/shipments?status=in_transit"), StringComparison.Ordinal);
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

        var issues = await PageAsync("/shipments?status=issue");
        Assert.Contains(order, issues, StringComparison.Ordinal);
        Assert.Contains("GLS-123456", issues, StringComparison.Ordinal);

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
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/shipments")).StatusCode);
    }

    [Fact]
    public async Task TheListShowsEachShipmentAndWhatCanBeDoneWithIt()
    {
        await ConfirmPlanAsync(browser);
        var first = (await database.RowsAsync("SELECT s.id, s.order_number, s.carrier_id, o.client, o.city, o.county, s.parcels FROM shipments s JOIN orders o ON o.number = s.order_number ORDER BY s.updated_at DESC, s.id DESC LIMIT 1"))[0]!;
        var (id, order, carrierId) = (first["id"]!.GetValue<long>(), first["order_number"]!.GetValue<string>(), first["carrier_id"]!.GetValue<string>());
        var total = await database.ValueAsync<int>("SELECT count(*) FROM shipments");

        var page = await PageAsync("/shipments");
        Assert.Contains("<title>Expedieri · Logistics</title>", page, StringComparison.Ordinal);
        Assert.Contains($"Toate expedierile · {total}", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"track\"", page, StringComparison.Ordinal); // niciun transportator cu integrare
        var row = Row(page, order);
        Assert.Contains($"<tr data-shipment=\"{id}\" data-order=\"{order}\">", row, StringComparison.Ordinal);
        Assert.Contains($"<td class=\"d-none d-sm-table-cell\"><span class=\"cell-clip\" title=\"{first["client"]}\">{first["client"]}</span></td>", row, StringComparison.Ordinal);
        Assert.Contains($"<td class=\"d-none d-sm-table-cell\"><span class=\"cell-clip is-short\" title=\"{first["city"]}, {first["county"]}\">{first["city"]}, {first["county"]}</span></td>", row, StringComparison.Ordinal);
        Assert.Contains("<span class=\"badge method-badge lane-carrier-", row, StringComparison.Ordinal);
        Assert.Contains($"<td class=\"num\">{first["parcels"]}</td>", row, StringComparison.Ordinal);
        Assert.Matches("<td class=\"mono\">\\s*—\\s*</td>", row); // fără AWB
        Assert.Contains("<span class=\"status-chip\"><span class=\"statusbar-dot\" aria-hidden=\"true\"></span>De expediat</span>", row, StringComparison.Ordinal);
        Assert.Contains("data-action=\"awb\" title=\"Pune AWB-ul de la transportator\">AWB</button>", row, StringComparison.Ordinal); // de mână
        Assert.Contains("data-status=\"cancelled\" data-title=\"Anulată\">Anulată</button>", row, StringComparison.Ordinal);
        Assert.DoesNotContain("data-status=\"booked\"", row, StringComparison.Ordinal); // AWB-ul nu se pune din meniu
        Assert.Contains("data-action=\"events\">Pașii expedierii</button>", row, StringComparison.Ordinal);
        Assert.Contains("<td class=\"cell-muted\" title=\"2026-11-18 17:00\">18.11 17:00</td>", row, StringComparison.Ordinal);

        // cu AWB: anularea lui duce înapoi la „De expediat”
        await browser.JsonAsync(HttpMethod.Put, $"/api/shipments/{id}/awb", new JsonObject { ["awb"] = "GLS-123456" });
        var booked = Row(await PageAsync("/shipments?status=booked"), order);
        Assert.Contains("<span class=\"status-chip is-accent\">", booked, StringComparison.Ordinal);
        Assert.Contains("GLS-123456", booked, StringComparison.Ordinal);
        Assert.Contains("data-status=\"ready\" data-title=\"De expediat (AWB anulat)\">Anulează AWB-ul</button>", booked, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"awb\"", booked, StringComparison.Ordinal);
        Assert.DoesNotContain("Etichetă", booked, StringComparison.Ordinal); // doar cu integrare

        // filtrele: căutarea (comanda, clientul, AWB-ul), transportatorul; unul necunoscut e ca lipsă
        var byAwb = await PageAsync("/shipments?q=gls-123");
        Assert.Equal([order], Orders(byAwb));
        Assert.Contains("AWB generat · 1", await PageAsync("/shipments?status=booked"), StringComparison.Ordinal);
        Assert.Contains("<option value=\"booked\" selected=\"selected\">AWB generat", await PageAsync("/shipments?status=booked"), StringComparison.Ordinal);
        var byCarrier = await PageAsync($"/shipments?carrier={carrierId}");
        Assert.Contains($"<option value=\"{carrierId}\" selected=\"selected\">", byCarrier, StringComparison.Ordinal);
        Assert.Equal(await database.ValueAsync<int>("SELECT count(*) FROM shipments WHERE carrier_id = @carrierId", new { carrierId }), Orders(byCarrier).Count);
        Assert.Equal(total, Orders(await PageAsync("/shipments?carrier=nimeni")).Count);
        Assert.Contains("href=\"/shipments?status=booked&amp;q=gls\"", await PageAsync("/shipments?q=gls"), StringComparison.Ordinal); // meniul păstrează căutarea
        var filtered = await PageAsync($"/shipments?status=booked&q=gls&carrier={carrierId}&page=2");
        Assert.Contains("href=\"/shipments?status=booked\">Resetează filtrele</a>", filtered, StringComparison.Ordinal);

        // o comandă ștearsă: fără client și localitate; o stare necunoscută e „Anulată”
        await database.ExecuteAsync("DELETE FROM orders WHERE number = @order", new { order });
        await database.ExecuteAsync("UPDATE shipments SET status = 'pierduta' WHERE id = @id", new { id });
        var orphan = Row(await PageAsync("/shipments"), order);
        Assert.Contains("<td class=\"d-none d-sm-table-cell\"><span class=\"cell-clip\" title=\"\">—</span></td>", orphan, StringComparison.Ordinal);
        Assert.Contains("<td class=\"d-none d-sm-table-cell\"><span class=\"cell-clip is-short\" title=\"\">—</span></td>", orphan, StringComparison.Ordinal);
        Assert.Contains("Anulată</span>", orphan, StringComparison.Ordinal);
    }

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    private static List<string> Orders(string page) =>
        [.. System.Text.RegularExpressions.Regex.Matches(page, "<tr data-shipment=\"\\d+\" data-order=\"([^\"]+)\">").Select(m => m.Groups[1].Value)];

    private static string Row(string page, string order)
    {
        var start = page.IndexOf($"data-order=\"{order}\">", StringComparison.Ordinal);
        Assert.True(start >= 0, $"Lipsește {order}");

        return page[page.LastIndexOf("<tr", start, StringComparison.Ordinal)..page.IndexOf("</tr>", start, StringComparison.Ordinal)];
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
