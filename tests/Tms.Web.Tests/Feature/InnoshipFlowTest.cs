using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tms.Tests.Support;
using Tms.Web.Accounts;
using Tms.Web.Modules.Shipping.Infrastructure;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Integrarea Innoship cap-coadă, prin HTTP, cu Innoship simulat (din
/// <c>tests/Feature/InnoshipFlowTest.php</c>): AWB-ul și eticheta vin de la Innoship, iar
/// stările prin urmărire, prin webhook, prin comanda <c>tms:urmarire</c> și prin urmărirea
/// periodică. Cheia API în Setări e în <see cref="SettingsApiTest"/>.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class InnoshipFlowTest(TestDatabase database) : IAsyncLifetime
{
    private readonly FakeHttp innoship = new FakeHttp()
        .On("POST", "api.innoship.com/api/Order", 201, new JsonObject { ["courierShipmentId"] = "987654321", ["courier"] = 3, ["trackPageUrl"] = "https://track.test/987654321" })
        .On("GET", "api.innoship.com/api/Label/", 200, "%PDF-1.4 eticheta", "application/pdf")
        .On("POST", "query.innoship.com/", 200, new JsonArray(new JsonObject { ["shipmentAwb"] = "987654321", ["currentStatusId"] = 20, ["currentStatus"] = "In Transit" }));

    private TmsApp app = null!;

    private TestBrowser browser = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
        await StartAsync(trackEveryMinutes: 0);
        await app.AddUsersAsync();
        await LoginAsync();
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task AwbLabelAndStatusesComeFromInnoship()
    {
        var id = await ConfirmedCurierShipmentAsync();
        var ready = await ShipmentsPageAsync();
        Assert.Contains("data-action=\"track\"", ready, StringComparison.Ordinal); // e un transportator cu integrare
        Assert.Contains($"<tr data-shipment=\"{id}\"", ready, StringComparison.Ordinal);
        Assert.Contains("data-action=\"generate\" title=\"Generează AWB-ul prin integrarea transportatorului\">Generează AWB</button>", ready, StringComparison.Ordinal);

        var generated = (await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/generate")).Body!["shipment"]!;
        Assert.Equal(("987654321", "https://track.test/987654321"), (generated["awb"]!.GetValue<string>(), generated["trackingUrl"]!.GetValue<string>()));
        var page = await ShipmentsPageAsync();
        Assert.Contains("<a href=\"https://track.test/987654321\" target=\"_blank\" rel=\"noopener\" title=\"Urmărește la transportator\">987654321</a>", page, StringComparison.Ordinal);
        Assert.Contains($"<a class=\"btn btn-sm btn-outline-secondary\" href=\"/shipments/{id}/label\" target=\"_blank\" title=\"Eticheta PDF de lipit pe colet\">Etichetă</a>", page, StringComparison.Ordinal);
        var order = innoship.Requests.Single(r => r.Url.EndsWith("/api/Order", StringComparison.Ordinal));
        Assert.Equal(("cheie-secreta", "DEP-1"), (order.Headers["X-Api-Key"], order.Json!["externalClientLocation"]!.GetValue<string>()));

        var label = await browser.GetAsync($"/shipments/{id}/label");
        Assert.Equal(("application/pdf", "%PDF-1.4 eticheta"), (label.Content.Headers.ContentType?.MediaType, await label.Content.ReadAsStringAsync()));

        Assert.Equal("""{"changed":1}""", (await browser.JsonAsync(HttpMethod.Post, "/api/shipments/track")).Text);
        Assert.Equal("in_transit", await StatusOfAsync(id));

        // webhook: tokenul firmei; cu altul, 404
        var webhook = new Uri((await browser.JsonAsync(HttpMethod.Get, "/api/shipments/webhooks")).Body!["innoship"]!.GetValue<string>()).AbsolutePath;
        using var outside = app.Browser(); // Innoship: fără cont, fără cookie-uri
        Assert.Equal(HttpStatusCode.NotFound, (await outside.JsonAsync(HttpMethod.Post, webhook.Replace("/webhooks/innoship/", "/webhooks/innoship/x", StringComparison.Ordinal), new JsonArray())).Status);
        // o singură expediere (fără listă) se primește și ea
        Assert.Equal("""{"changed":1}""", (await outside.JsonAsync(HttpMethod.Post, webhook, new JsonObject { ["shipmentAwb"] = "987654321", ["currentStatusId"] = 100, ["currentStatus"] = "Delivered" })).Text);
        Assert.Equal("delivered", await StatusOfAsync(id));
        Assert.Equal("""{"changed":0}""", (await outside.JsonAsync(HttpMethod.Post, webhook, new JsonArray(new JsonObject { ["shipmentAwb"] = "987654321", ["currentStatusId"] = 20 }))).Text); // după livrare, nimic înapoi
    }

    [Fact]
    public async Task WhenInnoshipDoesNotAnswerThePageAsksToResolveTheShipment()
    {
        var id = await ConfirmedCurierShipmentAsync();
        innoship.On("POST", "api.innoship.com/api/Order", 0); // nu răspunde: poate a făcut AWB-ul, poate nu

        var failed = await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/generate");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, failed.Status);
        Assert.Equal(
            """{"error":"Innoship: serverul nu răspunde. Nu se știe dacă AWB-ul s-a generat: verifică la transportator, apoi lămurește expedierea.","unanswered":true}""",
            failed.Text);

        var row = Row(await ShipmentsPageAsync(), id);
        Assert.Contains("Generarea AWB-ului cerută la 17:00 · fără răspuns, de lămurit", row, StringComparison.Ordinal);
        Assert.Contains("data-action=\"resolve\" data-kind=\"book\"", row, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"generate\"", row, StringComparison.Ordinal);
        Assert.Contains("O expediere fără răspuns de la transportator", (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Text, StringComparison.Ordinal);

        Assert.Equal("Spune dacă s-a făcut la transportator.", (await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/resolve", new JsonObject())).Body!["error"]!.GetValue<string>());
        var resolved = await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/resolve", new JsonObject { ["done"] = true, ["awb"] = "987654321" });
        Assert.Equal(HttpStatusCode.OK, resolved.Status);
        Assert.Equal(("booked", "987654321"), (await StatusOfAsync(id), await database.ValueAsync<string>("SELECT awb FROM shipments WHERE id = @id", new { id })));
        Assert.DoesNotContain("shipping.unanswered", (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAwbThatCouldNotBeSavedIsToldAndResolvedOnceItsAnswerTimeIsOver()
    {
        var id = await ConfirmedCurierShipmentAsync();
        await using (await database.RefuseInsertsAsync("shipment_events", "NEW.note LIKE 'AWB % generat de %'")) // baza cade după răspunsul Innoship
        {
            var failed = await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/generate");
            Assert.Equal(
                """{"error":"Curier a generat AWB-ul 987654321, dar nu s-a putut salva. Expedierea rămâne cu cererea în așteptare: lămurește-o cu AWB-ul acesta."}""",
                failed.Text);
        }

        // cererea a rămas, dar încă poate veni un răspuns: nimeni nu o lămurește încă
        var row = Row(await ShipmentsPageAsync(), id);
        Assert.Contains("Generarea AWB-ului cerută la 17:00 · se așteaptă răspunsul", row, StringComparison.Ordinal);
        Assert.Contains("disabled>Se așteaptă…</button>", row, StringComparison.Ordinal);
        Assert.Contains("Rezultatul încă poate veni", (await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/resolve", new JsonObject { ["done"] = true, ["awb"] = "987654321" })).Text, StringComparison.Ordinal);

        app.Clock.Advance(TimeSpan.FromMinutes(3));
        Assert.Contains("data-action=\"resolve\" data-kind=\"book\"", Row(await ShipmentsPageAsync(), id), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/resolve", new JsonObject { ["done"] = true, ["awb"] = "987654321" })).Status);
        Assert.Equal("booked", await StatusOfAsync(id));
        Assert.Single(innoship.Requests, r => r.Url.EndsWith("/api/Order", StringComparison.Ordinal)); // un singur AWB cerut
    }

    [Fact]
    public async Task OnlyAnAdminGetsTheWebhookAddress()
    {
        using var dispatcher = app.Browser();
        await dispatcher.LoginAsync("dispecer@example.com");

        Assert.Equal(HttpStatusCode.Forbidden, (await dispatcher.JsonAsync(HttpMethod.Get, "/api/shipments/webhooks")).Status);
    }

    [Fact]
    public async Task TheTrackingCommandAsksTheCarriers()
    {
        var id = await ConfirmedCurierShipmentAsync();
        await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/generate");

        var terminal = new Terminal();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<TrackShipmentsCommand>().RunAsync(terminal));
        }

        Assert.Equal(["1 expedieri cu stare nouă"], terminal.Infos);
        Assert.Equal("in_transit", await StatusOfAsync(id));
    }

    [Fact]
    public async Task TheAppTracksByItselfEveryFifteenMinutes()
    {
        var id = await ConfirmedCurierShipmentAsync();
        await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/generate");
        browser.Dispose();
        await app.DisposeAsync();

        await StartAsync(trackEveryMinutes: 15);
        _ = app.Services; // pornește aplicația (și urmărirea)
        app.Clock.Advance(TimeSpan.FromMinutes(15));

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (await StatusOfAsync(id) != "in_transit" && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100);
        }
        Assert.Equal("in_transit", await StatusOfAsync(id));
        await LoginAsync();
    }

    private async Task StartAsync(int trackEveryMinutes)
    {
        app = new TmsApp(http: innoship, trackEveryMinutes: trackEveryMinutes);
        await Task.CompletedTask;
    }

    private async Task LoginAsync()
    {
        browser = app.Browser();
        await browser.LoginAsync("admin@example.com");
    }

    /// <summary>
    /// Setările cu „curier” legat de Innoship, comenzile cu telefon (din ERP), planul confirmat;
    /// întoarce expedierea de la „curier”.
    /// </summary>
    private async Task<long> ConfirmedCurierShipmentAsync()
    {
        var settings = (await browser.JsonAsync(HttpMethod.Get, "/api/settings")).Body!["settings"]!.DeepClone();
        settings["company"]!["name"] = "Firma Test SRL";
        var curier = settings["carriers"]![1]!.AsObject();
        curier["integration"] = "innoship";
        curier["apiKey"] = "cheie-secreta";
        curier["options"] = new JsonObject { ["location"] = "DEP-1", ["courierId"] = "", ["serviceId"] = "1" };
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Put, "/api/settings", settings)).Status);

        await database.ExecuteAsync("UPDATE orders SET phone = '0722000000'");
        await ShipmentsTest.ConfirmPlanAsync(browser);

        return await database.ValueAsync<long>("SELECT id FROM shipments WHERE carrier_id = 'curier' ORDER BY id LIMIT 1");
    }

    private Task<string?> StatusOfAsync(long id) => database.ValueAsync<string>("SELECT status FROM shipments WHERE id = @id", new { id });

    /// <summary>Rândul expedierii din pagina Expedieri.</summary>
    private static string Row(string page, long id)
    {
        var start = page.IndexOf($"<tr data-shipment=\"{id}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, $"Expedierea {id} nu e în pagină.");

        return page[start..page.IndexOf("</tr>", start, StringComparison.Ordinal)];
    }

    // pagina Expedieri, doar cele de la „curier” (sunt pe prima pagină)
    private async Task<string> ShipmentsPageAsync()
    {
        var page = await browser.GetAsync("/shipments?carrier=curier");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        return await page.Content.ReadAsStringAsync();
    }

    private sealed class Terminal : ITerminal
    {
        public List<string> Infos { get; } = [];

        public string Secret(string question) => throw new InvalidOperationException();

        public void Info(string message) => Infos.Add(message);

        public void Error(string message) => Infos.Add("eroare: " + message);
    }
}
