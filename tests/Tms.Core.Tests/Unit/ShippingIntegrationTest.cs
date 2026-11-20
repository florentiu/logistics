using System.Text.Json.Nodes;
using Tms.History;
using Tms.Planning;
using Tms.Settings;
using Tms.Shipping;
using Tms.Shipping.Gateway;
using Tms.Shipping.Innoship;
using Tms.Tests.Support;
using Tms.Tests.Support.InMemory;
using Tms.Transport;
using S = Tms.Shipping.ShipmentStatus;

namespace Tms.Tests.Unit;

/// <summary>
/// Expedierile cu un transportator legat de Innoship (server simulat): AWB-ul se generează prin
/// API, anularea ajunge la Innoship, iar stările vin de la ei.
/// </summary>
public sealed class ShippingIntegrationTest
{
    private readonly FakeHttp http = new();
    private readonly InMemoryTms tms = new();

    public ShippingIntegrationTest()
    {
        // comenzile au telefon (vine din ERP); „curier” e legat de Innoship
        tms.Orders = new InMemoryOrders(TestData.Orders(phone: "0722000000"));
        tms.Gateways = new Gateways(new Dictionary<string, Func<Carrier, CancellationToken, ValueTask<ICarrierGateway>>>
        {
            ["innoship"] = (carrier, _) => ValueTask.FromResult<ICarrierGateway>(new InnoshipGateway(http, new InnoshipConfig(
                "cheie", carrier.Options.GetValueOrDefault("location").ToString(), null, 1, new Uri("https://api.test"), new Uri("https://query.test")))),
        });
    }

    [Fact]
    public async Task TheAwbIsGeneratedThroughTheIntegration()
    {
        var (shipping, curier, platforma) = await ConfirmedWithInnoship();
        http.On("POST", "/api/Order", 201, JsonNode.Parse("""{"courierShipmentId": "987654321", "courier": 3, "trackPageUrl": "https://track.test/987654321"}"""));

        var booked = await shipping.GenerateAsync(curier.Id!.Value);
        Assert.Equal((S.Booked, "987654321", "https://track.test/987654321", "3"), (booked.Status, booked.Awb, booked.TrackingUrl, booked.ExternalRef));
        Assert.Equal("DEP-1", http.Requests[0].Json!["externalClientLocation"]!.GetValue<string>());
        var last = (await shipping.EventsAsync(curier.Id.Value))[1];
        Assert.Equal((S.Booked, "AWB 987654321 generat de Curier", ShipmentEventSource.Carrier), (last.Status, last.Note, last.Source));
        Assert.Equal(HistoryAction.ShipmentBooked, tms.History.All[^1].Action);

        // la Curier AWB-ul nu se mai scrie de mână; la Platformă (manual) nu se generează
        await Refused(() => shipping.BookAsync(curier.Id.Value, "AWB1234"), "îl generează integrarea");
        await Refused(() => shipping.GenerateAsync(platforma.Id!.Value), "nu are integrare");
        await Refused(() => shipping.GenerateAsync(curier.Id.Value), "doar când e „De expediat”");
    }

    [Fact]
    public async Task CancellingTheAwbAlsoCancelsItAtInnoship()
    {
        var (shipping, curier, _) = await ConfirmedWithInnoship();
        http.On("POST", "/api/Order", 201, JsonNode.Parse("""{"courierShipmentId": "987654321", "courier": 3}"""))
            .On("DELETE", "/api/Order/3/awb/987654321", 200, JsonNode.Parse("""{"success": true}"""));
        await shipping.GenerateAsync(curier.Id!.Value);

        var back = await shipping.ChangeStatusAsync(curier.Id.Value, S.Ready);
        Assert.Equal((S.Ready, (string?)null, (string?)null), (back.Status, back.Awb, back.ExternalRef));
        Assert.Equal("DELETE", http.Requests[1].Method);
    }

    [Fact]
    public async Task StatusesComeFromTheCarrierAndLateOnesAreIgnored()
    {
        var (shipping, curier, _) = await ConfirmedWithInnoship();
        http.On("POST", "/api/Order", 201, JsonNode.Parse("""{"courierShipmentId": "987654321", "courier": 3}"""))
            .On("POST", "/api/Track/by-awb/with-return", 200, JsonNode.Parse("""[{"shipmentAwb": "987654321", "currentStatusId": 20, "currentStatus": "In Transit"}]"""));
        await shipping.GenerateAsync(curier.Id!.Value);

        Assert.Equal(1, await shipping.TrackAsync());
        Assert.Equal(0, await shipping.TrackAsync()); // aceeași stare: nimic nou

        var changed = await shipping.ApplyAsync(
        [
            new TrackingUpdate("987654321", S.Delivered, null, "Delivered"),
            new TrackingUpdate("987654321", S.InTransit, null, "In Transit"), // venită târziu, după livrare
            new TrackingUpdate("000", S.Delivered),                           // nu e un AWB al nostru
        ]);
        Assert.Equal(1, changed);
        var events = await shipping.EventsAsync(curier.Id.Value);
        Assert.Equal(["ready", "booked", "in_transit", "delivered"], events.Select(e => e.Status.Value));
        Assert.Equal((ShipmentEventSource.Carrier, "Delivered"), (events[3].Source, events[3].Note));
    }

    [Fact]
    public async Task WithoutAPhoneTheCourierIsNotAsked()
    {
        tms.Orders = new InMemoryOrders(TestData.Orders()); // fără telefon
        var (shipping, curier, _) = await ConfirmedWithInnoship();

        await Refused(() => shipping.GenerateAsync(curier.Id!.Value), "nu are telefon de contact");
        Assert.Empty(http.Requests); // Innoship nici nu a fost întrebat
    }

    /// <summary>Curierul pe Innoship, plan confirmat; o expediere la curier, una la platformă.</summary>
    private async Task<(ShippingService Shipping, Shipment Curier, Shipment Platforma)> ConfirmedWithInnoship()
    {
        var service = tms.Service();
        var carriers = CompanySettings.DefaultValues()["carriers"]!.AsArray();
        carriers[1]!["options"] = new JsonObject { ["location"] = "DEP-1" };
        carriers[1]!["integration"] = "innoship";
        await service.SaveSettingsAsync(CompanySettings.FromArray(new JsonObject { ["carriers"] = carriers.DeepClone() }));
        await service.MoveAsync((await service.PlanAsync()).Plan.Numbers(Method.Neplanificat), MoveTarget.ToCarrier("curier"));
        await service.ConfirmAsync();

        var all = tms.Shipments.All;

        return (tms.Shipping(TestClock.At(new DateTime(2026, 11, 19, 9, 0, 0))), all.First(s => s.CarrierId == "curier"), all.First(s => s.CarrierId == "platforma"));
    }

    private static async Task Refused(Func<Task> action, string message) =>
        Assert.Contains(message, (await Assert.ThrowsAsync<InvalidTransitionException>(action)).Message, StringComparison.Ordinal);
}
