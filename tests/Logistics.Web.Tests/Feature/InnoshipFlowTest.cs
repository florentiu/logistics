using System.Net;
using System.Text.Json.Nodes;
using Logistics.Infrastructure.Shipping;
using Logistics.Tests.Support;
using Logistics.Web.Commands;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Integrarea Innoship cap-coadă, prin HTTP, cu Innoship simulat: AWB-ul și eticheta vin de la Innoship, iar
/// stările prin urmărire, prin webhook, prin comanda <c>shipments track</c> și prin urmărirea
/// periodică. Cheia API în Setări e în <see cref="SettingsApiTest"/>.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class InnoshipFlowTest(TestDatabase database) : IAsyncLifetime
{
    private readonly FakeHttp innoship = new FakeHttp()
        .On("POST", "api.innoship.com/api/Order", 201, new JsonObject { ["courierShipmentId"] = "987654321", ["courier"] = 3, ["trackPageUrl"] = "https://track.test/987654321" })
        .On("GET", "api.innoship.com/api/Label/", 200, "%PDF-1.4 eticheta", "application/pdf")
        .On("POST", "query.innoship.com/", 200, new JsonArray(new JsonObject { ["shipmentAwb"] = "987654321", ["currentStatusId"] = 20, ["currentStatus"] = "In Transit" }));

    private TestApp app = null!;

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
        var ready = await ShipmentsAsync();
        Assert.True(ready["tracking"]!.GetValue<bool>()); // e un transportator cu integrare
        Assert.Equal("generate", Row(ready, id)["action"]!.GetValue<string>());

        var generated = (await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/generate")).Body!["shipment"]!;
        Assert.Equal(("987654321", "https://track.test/987654321"), (generated["awb"]!.GetValue<string>(), generated["trackingUrl"]!.GetValue<string>()));
        var booked = Row(await ShipmentsAsync(), id);
        Assert.Equal(("987654321", "https://track.test/987654321"), (booked["awb"]!.GetValue<string>(), booked["trackingUrl"]!.GetValue<string>()));
        Assert.Equal("label", booked["action"]!.GetValue<string>()); // eticheta, de la Innoship
        var order = innoship.Requests.Single(r => r.Url.EndsWith("/api/Order", StringComparison.Ordinal));
        Assert.Equal(("cheie-secreta", "DEP-1"), (order.Headers["X-Api-Key"], order.Json!["externalClientLocation"]!.GetValue<string>()));

        var label = await browser.GetAsync($"/api/shipments/{id}/label");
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
            "Innoship: serverul nu răspunde. Nu se știe dacă AWB-ul s-a generat: verifică la transportator, apoi lămurește expedierea.",
            failed.Body!["detail"]!.GetValue<string>());
        Assert.True(failed.Body["unanswered"]!.GetValue<bool>()); // pagina se ia din nou de la server

        var row = Row(await ShipmentsAsync(), id);
        Assert.Equal(("book", "Generarea AWB-ului", true), Pending(row));
        Assert.Equal("resolve", row["action"]!.GetValue<string>());
        Assert.Empty(row["next"]!.AsArray()); // cât o cerere la transportator așteaptă rezultatul, starea nu se schimbă
        Assert.Contains(
            (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray(),
            item => item!["title"]!.GetValue<string>().StartsWith("O expediere fără răspuns de la transportator", StringComparison.Ordinal));

        Assert.Equal("Spune dacă s-a făcut la transportator.", (await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/resolve", new JsonObject())).Body!["detail"]!.GetValue<string>());
        var resolved = await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/resolve", new JsonObject { ["done"] = true, ["awb"] = "987654321" });
        Assert.Equal(HttpStatusCode.OK, resolved.Status);
        Assert.Equal(("booked", "987654321"), (await StatusOfAsync(id), await database.QueryAsync(db => db.Shipments.Where(s => s.Id == id).Select(s => s.Awb).SingleAsync())));
        Assert.DoesNotContain("shipping.unanswered", (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAwbThatCouldNotBeSavedIsToldAndResolvedOnceItsAnswerTimeIsOver()
    {
        var id = await ConfirmedCurierShipmentAsync();
        using (database.RefuseInserts<ShipmentEventRow>(e => e.Note.StartsWith("AWB ", StringComparison.Ordinal) && e.Note.Contains(" generat de ", StringComparison.Ordinal))) // baza cade după răspunsul Innoship
        {
            var failed = await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/generate");
            Assert.Equal("Curier a generat AWB-ul 987654321, dar nu s-a putut salva. Expedierea rămâne cu cererea în așteptare: lămurește-o cu AWB-ul acesta.", failed.Body!["detail"]!.GetValue<string>());
        }

        // cererea a rămas, dar încă poate veni un răspuns: nimeni nu o lămurește încă
        var row = Row(await ShipmentsAsync(), id);
        Assert.Equal(("book", "Generarea AWB-ului", false), Pending(row));
        Assert.Equal(DateTimeOffset.Parse("2026-11-18T17:00:00+02:00", System.Globalization.CultureInfo.InvariantCulture), row["pending"]!["at"]!.GetValue<DateTimeOffset>());
        Assert.Equal("waiting", row["action"]!.GetValue<string>());
        Assert.Contains("Rezultatul încă poate veni", (await browser.JsonAsync(HttpMethod.Post, $"/api/shipments/{id}/resolve", new JsonObject { ["done"] = true, ["awb"] = "987654321" })).Body!["detail"]!.GetValue<string>(), StringComparison.Ordinal);

        app.Clock.Advance(TimeSpan.FromMinutes(3));
        Assert.Equal("resolve", Row(await ShipmentsAsync(), id)["action"]!.GetValue<string>());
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

        var terminal = new TestTerminal();
        Assert.Equal(0, await InstallationCommands.RunAsync(app.Services, ["shipments", "track"], terminal));

        Assert.Equal(["1 expedieri cu stare nouă"], terminal.Lines);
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
        app = new TestApp(http: innoship, trackEveryMinutes: trackEveryMinutes);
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
        curier["options"] = new JsonObject { ["location"] = "DEP-1", ["courierId"] = null, ["serviceId"] = 1 };
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Put, "/api/settings", settings)).Status);

        await database.ChangeAsync(db => db.Orders.ExecuteUpdateAsync(set => set.SetProperty(o => o.Phone, "0722000000")));
        await ShipmentsTest.ConfirmPlanAsync(browser);

        return await database.QueryAsync(db => db.Shipments.Where(s => s.CarrierId == "curier").OrderBy(s => s.Id).Select(s => s.Id).FirstAsync());
    }

    private Task<string?> StatusOfAsync(long id) => database.QueryAsync(db => db.Shipments.Where(s => s.Id == id).Select(s => s.Status).SingleOrDefaultAsync());

    /// <summary>Rândul expedierii din lista paginii Expedieri.</summary>
    private static JsonNode Row(JsonNode list, long id) =>
        list["shipments"]!.AsArray().Single(s => s!["id"]!.GetValue<long>() == id)!;

    /// <summary>Cererea la transportator rămasă pe expediere: ce s-a cerut și dacă o lămurește omul.</summary>
    private static (string Kind, string Title, bool Unanswered) Pending(JsonNode row) =>
        (row["pending"]!["kind"]!.GetValue<string>(), row["pending"]!["title"]!.GetValue<string>(), row["pending"]!["unanswered"]!.GetValue<bool>());

    // lista paginii Expedieri, doar cele de la „curier” (sunt pe prima pagină)
    private Task<JsonNode> ShipmentsAsync() => browser.GetJsonAsync("/api/shipments?carrier=curier");
}
