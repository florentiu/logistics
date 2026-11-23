using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Logistics.Domain.Orders;
using Logistics.Domain.Shared;
using Logistics.Domain.Shipping;
using Logistics.Domain.Shipping.Gateway;
using Logistics.Infrastructure.Innoship;
using Logistics.Tests.Support;
using S = Logistics.Domain.Shipping.ShipmentStatus;

namespace Logistics.Tests.Unit;

/// <summary>
/// Adaptorul Innoship pe un server simulat: cererile au forma din documentația lor (adrese,
/// antete, corp), răspunsurile devin AWB, etichetă și stări, iar erorile lor ajung ca mesaje
/// pentru oameni.
/// </summary>
public sealed class InnoshipTest
{
    private FakeHttp http = new();

    [Fact]
    public async Task BookingSendsTheOrderAsInnoshipExpectsAndReadsTheAwb()
    {
        http.On("POST", "/api/Order", 201, JsonNode.Parse("""{"courierShipmentId": "1234567890", "courier": 3, "trackPageUrl": "https://track.example/1234567890"}"""));

        var booking = await Gateway(courierId: null).BookAsync(Request());

        Assert.Equal(("1234567890", "https://track.example/1234567890", "3"), (booking.Awb, booking.TrackingUrl, booking.ExternalRef));
        var sent = http.Requests[0];
        Assert.Equal(("POST", "https://api.test/api/Order"), (sent.Method, sent.Url));
        Assert.Equal(new Dictionary<string, string> { ["X-Api-Key"] = "cheie-test", ["api-version"] = "1.0", ["Accept"] = "application/json" }, sent.Headers);
        var json = sent.Json!.AsObject();
        Assert.False(json.ContainsKey("courierId")); // fără curier: alege Innoship
        Assert.Equal(
            (1, "2026-11-18", "DEP-1", "CMD-1", "Sender"),
            (json["serviceId"]!.GetValue<int>(), json["shipmentDate"]!.GetValue<string>(), json["externalClientLocation"]!.GetValue<string>(), json["externalOrderId"]!.GetValue<string>(), json["payment"]!.GetValue<string>()));
        var to = json["addressTo"]!;
        Assert.Equal(
            ("Client SRL", "Constanța", "CT", "Str. Mării 3", "0722000000", "RO"),
            (to["name"]!.GetValue<string>(), to["localityName"]!.GetValue<string>(), to["countyName"]!.GetValue<string>(), to["addressText"]!.GetValue<string>(), to["phone"]!.GetValue<string>(), to["country"]!.GetValue<string>()));
        var content = json["content"]!;
        Assert.Equal((2, 13.5, "Încălțăminte"), (content["parcelsCount"]!.GetValue<int>(), content["totalWeight"]!.GetValue<double>(), content["contents"]!.GetValue<string>()));
        JsonAssert.Equal("""{"sequenceNo": 2, "size": {"width": 30, "height": 20, "length": 40}, "weight": 4.5, "type": "Parcel", "reference1": "CMD-1-02"}""", content["parcels"]![1]);

        await Gateway(courierId: 7).BookAsync(Request());
        Assert.Equal(7, http.Requests[1].Json!["courierId"]!.GetValue<int>()); // curierul ales în Setări
    }

    [Fact]
    public async Task InnoshipErrorsBecomeClearMessages()
    {
        await BookingFails(401, JsonNode.Parse("""{"message": "Unauthorized"}"""), "cheia API nu e acceptată");
        await BookingFails(400, JsonNode.Parse("""{"errors": {"addressTo.phone": ["Phone is required"]}}"""), "Innoship nu a generat AWB-ul: Phone is required");
        // erorile pot veni și ca listă, de texte sau de obiecte cu „message”
        await BookingFails(400, JsonNode.Parse("""{"errors": ["Phone is required"]}"""), "Innoship nu a generat AWB-ul: Phone is required");
        await BookingFails(400, JsonNode.Parse("""{"errors": [{"field": "addressTo.phone", "message": "Phone is required"}]}"""), "Innoship nu a generat AWB-ul: Phone is required");
    }

    [Fact]
    public async Task AnAwbSentAsANumberIsStillTheAwb()
    {
        http.On("POST", "/api/Order", 201, JsonNode.Parse("""{"courierShipmentId": 1234567890, "courier": "3"}"""));

        var booking = await Gateway().BookAsync(Request());

        Assert.Equal(("1234567890", "3"), (booking.Awb, booking.ExternalRef));
    }

    [Fact]
    public void OneShipmentWithOtherFieldsDoesNotHideTheOthers()
    {
        var tracking = InnoshipGateway.TrackingFrom(JsonNode.Parse("""
            [
                {"shipmentAwb": 1234567890, "currentStatusId": "30", "currentStatus": "Out for Delivery"},
                {"shipmentAwb": "555", "currentStatusId": {"cod": 30}},
                {"shipmentAwb": "777", "currentStatusId": 100}
            ]
            """)!);

        Assert.Equal([("1234567890", (int?)30), ("777", (int?)100)], tracking.Select(t => (t.ShipmentAwb, t.CurrentStatusId)));
        Assert.Equal("1", Assert.Single(InnoshipGateway.TrackingFrom(JsonNode.Parse("""{"shipmentAwb": "1"}""")!)).ShipmentAwb); // webhook: o singură expediere
    }

    [Fact]
    public async Task WithoutAClearAnswerTheOutcomeIsUnknown()
    {
        // o eroare la ei: poate AWB-ul s-a generat, poate nu
        http.On("POST", "/api/Order", 502, "Bad Gateway");
        var failed = await Assert.ThrowsAsync<UncertainGatewayException>(() => Gateway().BookAsync(Request()));
        Assert.Equal("Innoship: eroare la server (502).", failed.Message);

        http = new FakeHttp(); // nimic pus: serverul nu răspunde
        var silent = await Assert.ThrowsAsync<UncertainGatewayException>(() => Gateway().BookAsync(Request()));
        Assert.Equal("Innoship: serverul nu răspunde.", silent.Message);

        // a răspuns că a mers, dar fără un AWB care se poate citi: poate l-a generat, deci nu e refuz
        http = new FakeHttp().On("POST", "/api/Order", 201, JsonNode.Parse("""{"courier": 3}"""));
        var unreadable = await Assert.ThrowsAsync<UncertainGatewayException>(() => Gateway().BookAsync(Request()));
        Assert.Equal("Innoship a răspuns fără un AWB care se poate citi.", unreadable.Message);
    }

    [Fact]
    public async Task LabelCancelAndTrackingUseTheCourierChosenAtBooking()
    {
        var booked = Shipment().Book("1234567890", RomanianClock.At(new DateTime(2026, 11, 18, 19, 0, 0))).Linked("https://track.example", "3");
        http.On("GET", "/api/Label/by-courier/3/awb/1234567890", 200, "%PDF-1.4 eticheta", "application/pdf")
            .On("DELETE", "/api/Order/3/awb/1234567890", 200, JsonNode.Parse("""{"success": true}"""))
            .On("POST", "/api/Track/by-awb/with-return", 200, JsonNode.Parse("""
                [
                    {"shipmentAwb": "1234567890", "currentStatusId": 30, "currentStatus": "Out for Delivery", "history": [{"eventDate": "2026-11-19T08:15:00Z"}]},
                    {"shipmentAwb": "555", "currentStatusId": 90, "currentStatus": "Custom"}
                ]
                """)); // al doilea nu spune nimic despre colet
        var gateway = Gateway();

        var label = await gateway.LabelAsync(booked);
        Assert.Equal(("%PDF-1.4 eticheta", "application/pdf", "awb-1234567890.pdf"), (Encoding.UTF8.GetString(label.Content.Span), label.ContentType, label.FileName));
        Assert.Contains("format=A6", http.Requests[0].Url, StringComparison.Ordinal);

        await gateway.CancelAsync(booked);
        Assert.Equal("DELETE", http.Requests[1].Method);

        var updates = await gateway.TrackAsync([booked]);
        Assert.Equal("https://query.test/api/Track/by-awb/with-return", http.Requests[2].Url);
        JsonAssert.Equal("""{"courier": 3, "awbList": ["1234567890"]}""", http.Requests[2].Json);
        var update = Assert.Single(updates);
        Assert.Equal(
            ("1234567890", S.OutForDelivery, "Out for Delivery", "2026-11-19 10:15"), // 08:15 UTC = 10:15, ora României
            (update.Awb, update.Status, update.Note, update.At?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));

        http.On("DELETE", "/api/Order/3/awb/1234567890", 200, JsonNode.Parse("""{"success": false, "message": "Already picked up"}"""));
        var refused = await Assert.ThrowsAsync<GatewayException>(() => gateway.CancelAsync(booked));
        Assert.Contains("Already picked up", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, S.Booked)]
    [InlineData(3, S.HandedOver)]
    [InlineData(20, S.InTransit)]
    [InlineData(36, S.Issue)] // Not Home
    [InlineData(100, S.Delivered)]
    [InlineData(104, S.Returned)]
    [InlineData(107, S.Cancelled)]
    [InlineData(109, null)]   // Tracking expired
    [InlineData(999, null)]
    public void InnoshipStatusesMapOntoOurs(int code, S? status) => Assert.Equal(status, InnoshipStatus.ToStatus(code));

    private async Task BookingFails(int status, object? body, string message)
    {
        http.On("POST", "/api/Order", status, body);
        var refused = await Assert.ThrowsAsync<GatewayException>(() => Gateway().BookAsync(Request()));
        Assert.Contains(message, refused.Message, StringComparison.Ordinal);
    }

    private InnoshipGateway Gateway(int? courierId = null) =>
        new(http, new InnoshipConfig("cheie-test", "DEP-1", courierId, 1, new Uri("https://api.test"), new Uri("https://query.test")));

    private static Shipment Shipment() =>
        Logistics.Domain.Shipping.Shipment.Ready("CMD-1", new DateOnly(2026, 11, 18), "innoship", 2, RomanianClock.At(new DateTime(2026, 11, 18, 19, 0, 0)));

    private static ShipmentRequest Request() => new(
        Shipment(),
        new Address("Firma Mea SRL", "Firma Mea SRL", "Str. Depozitului 1", "București", "B"),
        new Address("Client SRL", "Client SRL", "Str. Mării 3", "Constanța", "CT", "900001", "0722000000"),
        [new Package(40, 30, 30, 9), new Package(40, 30, 20, 4.5)],
        "Încălțăminte");
}
