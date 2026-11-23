using System.Text.Json.Nodes;
using Logistics.History.Domain;
using Logistics.Planning.Domain;
using Logistics.Settings.Domain;
using Logistics.Settings.Domain.Transport;
using Logistics.Shipping.Domain;
using Logistics.Shipping.Domain.Gateway;
using Logistics.Shipping.Domain.Innoship;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using S = Logistics.Shipping.Domain.ShipmentStatus;

namespace Logistics.Tests.Unit;

/// <summary>
/// Expedierile cu un transportator legat de Innoship (server simulat): AWB-ul se generează prin
/// API, anularea ajunge la Innoship, iar stările vin de la ei.
/// </summary>
public sealed class ShippingIntegrationTest
{
    private readonly FakeHttp http = new();
    private readonly InMemoryDomain core = new();

    public ShippingIntegrationTest()
    {
        // comenzile au telefon (vine din ERP); „curier” e legat de Innoship
        core.Orders = new InMemoryOrders(TestData.Orders(phone: "0722000000"));
        core.Gateways = new Gateways(new Dictionary<string, Func<Carrier, CancellationToken, ValueTask<ICarrierGateway>>>
        {
            ["innoship"] = (carrier, _) => ValueTask.FromResult<ICarrierGateway>(new InnoshipGateway(http, new InnoshipConfig(
                "cheie", carrier.Innoship!.Location, null, 1, new Uri("https://api.test"), new Uri("https://query.test")))),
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
        Assert.Equal(HistoryAction.ShipmentBooked, core.History.All[^1].Action);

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
        core.Orders = new InMemoryOrders(TestData.Orders()); // fără telefon
        var (shipping, curier, _) = await ConfirmedWithInnoship();

        await Refused(() => shipping.GenerateAsync(curier.Id!.Value), "nu are telefon de contact");
        Assert.Empty(http.Requests); // Innoship nici nu a fost întrebat
    }

    [Fact]
    public async Task ASecondClickWhileTheCarrierIsAskedIsRefused()
    {
        var held = new HeldCarrier();
        core.Gateways = new Gateways(new Dictionary<string, Func<Carrier, CancellationToken, ValueTask<ICarrierGateway>>>
        {
            ["innoship"] = (_, _) => ValueTask.FromResult<ICarrierGateway>(held),
        });
        var (shipping, curier, _) = await ConfirmedWithInnoship();

        var first = shipping.GenerateAsync(curier.Id!.Value);
        await held.Asked.WaitAsync(Patience); // primul clic: transportatorul are cererea și încă n-a răspuns
        // al doilea clic e refuzat pe loc; dacă ar ajunge și el la transportator, ar aștepta un răspuns care nu vine
        await Refused(
            () => shipping.GenerateAsync(curier.Id.Value).WaitAsync(Patience),
            "Se așteaptă rezultatul de la transportator: generarea AWB-ului, cerută de Ana Test la 09:00");

        held.Answer(new Booking("987654321"));
        Assert.Equal((S.Booked, "987654321", (CarrierRequest?)null), ((await first).Status, (await first).Awb, (await first).Pending));
        Assert.Equal(1, held.Calls); // un singur AWB cerut
    }

    [Fact]
    public async Task WithoutAClearAnswerTheShipmentWaitsForSomeoneToCheck()
    {
        var (_, curier, _) = await ConfirmedWithInnoship(); // Innoship nu răspunde (nimic pus)
        var shipping = core.Shipping(TestClock.At(new DateTime(2026, 11, 19, 9, 0, 0)));
        var id = curier.Id!.Value;

        var failed = await Assert.ThrowsAsync<UncertainGatewayException>(() => shipping.GenerateAsync(id));
        Assert.Equal("Innoship: serverul nu răspunde. Nu se știe dacă AWB-ul s-a generat: verifică la transportator, apoi lămurește expedierea.", failed.Message);
        var waiting = Shipment(id);
        Assert.Equal((S.Ready, CarrierRequestKind.Book, true), (waiting.Status, waiting.Pending?.Kind, waiting.Pending?.Unknown));

        // încă un clic ar putea face al doilea AWB: refuzat, Innoship nu e întrebat din nou
        await Refused(() => shipping.GenerateAsync(id), "Se așteaptă rezultatul de la transportator");
        await Refused(() => shipping.ChangeStatusAsync(id, S.Cancelled), "Se așteaptă rezultatul de la transportator");
        Assert.Single(http.Requests);

        // dispecerul a găsit AWB-ul în contul Innoship
        var resolved = await shipping.ResolveAsync(id, done: true, awb: "987654321");
        Assert.Equal((S.Booked, "987654321", (CarrierRequest?)null), (resolved.Status, resolved.Awb, resolved.Pending));
        Assert.Equal(
            ["Din planul confirmat", failed.Message, "Generarea AWB-ului la Curier, lămurită: s-a generat, AWB 987654321"],
            (await shipping.EventsAsync(id)).Select(e => e.Note));
        Assert.Equal("Generarea AWB-ului la Curier: s-a generat, AWB 987654321", core.History.All[^1].Description());
    }

    [Fact]
    public async Task AClearRefusalLeavesNothingWaiting()
    {
        var (shipping, curier, _) = await ConfirmedWithInnoship();
        var id = curier.Id!.Value;
        http.On("POST", "/api/Order", 400, JsonNode.Parse("""{"message": "Adresa nu e validă"}"""));

        var refused = await Assert.ThrowsAsync<GatewayException>(() => shipping.GenerateAsync(id)); // un refuz, nu un rezultat necunoscut
        Assert.Equal("Innoship nu a generat AWB-ul: Adresa nu e validă", refused.Message);
        Assert.Equal((S.Ready, (CarrierRequest?)null), (Shipment(id).Status, Shipment(id).Pending));
        Assert.Equal(refused.Message, (await shipping.EventsAsync(id))[^1].Note);

        http.On("POST", "/api/Order", 201, JsonNode.Parse("""{"courierShipmentId": "987654321", "courier": 3}"""));
        Assert.Equal(S.Booked, (await shipping.GenerateAsync(id)).Status); // adresa corectată: merge
    }

    [Fact]
    public async Task AWaitingRequestIsResolvedOnlyOnceTheAnswerCannotComeAnymore()
    {
        var (_, curier, _) = await ConfirmedWithInnoship();
        var clock = TestClock.At(new DateTime(2026, 11, 19, 9, 0, 0));
        var shipping = core.Shipping(clock);
        var id = curier.Id!.Value;
        // aplicația a căzut între apel și salvare: cererea a rămas, fără să se știe că nu vine răspunsul
        await core.Shipments.SaveAsync(Shipment(id).Asked(CarrierRequestKind.Book, "Ana Test", clock.GetLocalNow()));

        await Refused(() => shipping.ResolveAsync(id, done: false), "Rezultatul încă poate veni (generarea AWB-ului, cerută de Ana Test la 09:00)");
        clock.Advance(CarrierRequest.AnswerTime + TimeSpan.FromSeconds(1));
        await Refused(() => shipping.ResolveAsync(id, done: true), "Scrie AWB-ul găsit la transportator");

        var settled = await shipping.ResolveAsync(id, done: false); // nu era în contul Innoship
        Assert.Equal((S.Ready, (CarrierRequest?)null), (settled.Status, settled.Pending));
        await Refused(() => shipping.ResolveAsync(id, done: false), "nu așteaptă niciun rezultat");

        http.On("POST", "/api/Order", 201, JsonNode.Parse("""{"courierShipmentId": "987654321", "courier": 3}"""));
        Assert.Equal(S.Booked, (await shipping.GenerateAsync(id)).Status); // se poate cere din nou
    }

    [Fact]
    public async Task ACancelWithoutAClearAnswerKeepsTheAwbUntilSomeoneChecks()
    {
        var (shipping, curier, _) = await ConfirmedWithInnoship();
        var id = curier.Id!.Value;
        http.On("POST", "/api/Order", 201, JsonNode.Parse("""{"courierShipmentId": "987654321", "courier": 3}"""))
            .On("DELETE", "/api/Order/3/awb/987654321", 503, "Service Unavailable");
        await shipping.GenerateAsync(id);

        var failed = await Assert.ThrowsAsync<UncertainGatewayException>(() => shipping.ChangeStatusAsync(id, S.Ready));
        Assert.Equal("Innoship: eroare la server (503). Nu se știe dacă AWB-ul s-a anulat: verifică la transportator, apoi lămurește expedierea.", failed.Message);
        Assert.Equal((S.Booked, "987654321", CarrierRequestKind.Cancel), (Shipment(id).Status, Shipment(id).Awb, Shipment(id).Pending?.Kind));
        Assert.Equal(0, await shipping.ApplyAsync([new TrackingUpdate("987654321", S.InTransit)])); // urmărirea așteaptă și ea

        var cancelled = await shipping.ResolveAsync(id, done: true); // în contul Innoship, AWB-ul e anulat
        Assert.Equal((S.Ready, (string?)null, (CarrierRequest?)null), (cancelled.Status, cancelled.Awb, cancelled.Pending));
        Assert.Equal("Anularea AWB-ului la Curier: s-a anulat", core.History.All[^1].Description());
    }

    /// <summary>Cât așteaptă un test după un pas care ar trebui să se termine pe loc: altfel pică, nu se blochează.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private Shipment Shipment(int id) => core.Shipments.All.Single(s => s.Id == id);

    /// <summary>
    /// Un transportator care primește cererea de AWB și răspunde abia când îi spune testul: așa
    /// se vede ce se întâmplă cât cererea e pe drum.
    /// </summary>
    private sealed class HeldCarrier : ICarrierGateway
    {
        private readonly TaskCompletionSource asked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<Booking> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Calls { get; private set; }

        /// <summary>Transportatorul a primit cererea.</summary>
        public Task Asked => asked.Task;

        public void Answer(Booking booking) => answer.SetResult(booking);

        public Task<Booking> BookAsync(ShipmentRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            asked.TrySetResult();

            return answer.Task;
        }

        public Task<LabelFile> LabelAsync(Shipment shipment, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task CancelAsync(Shipment shipment, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<TrackingUpdate>> TrackAsync(IReadOnlyList<Shipment> shipments, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    /// <summary>Curierul pe Innoship, plan confirmat; o expediere la curier, una la platformă.</summary>
    private async Task<(ShippingService Shipping, Shipment Curier, Shipment Platforma)> ConfirmedWithInnoship()
    {
        var service = core.Service();
        var defaults = new SettingsDocument();
        await service.SaveSettingsAsync(CompanySettings.From(defaults with
        {
            Carriers = [defaults.Carriers[0], defaults.Carriers[1] with { Integration = Carrier.InnoshipIntegration, Options = new CarrierOptionsDocument { Location = "DEP-1" } }],
        }));
        await service.MoveAsync((await service.PlanAsync()).Plan.Numbers(Method.Neplanificat), MoveTarget.ToCarrier("curier"));
        await service.ConfirmAsync();

        var all = core.Shipments.All;

        return (core.Shipping(TestClock.At(new DateTime(2026, 11, 19, 9, 0, 0))), all.First(s => s.CarrierId == "curier"), all.First(s => s.CarrierId == "platforma"));
    }

    private static async Task Refused(Func<Task> action, string message) =>
        Assert.Contains(message, (await Assert.ThrowsAsync<InvalidTransitionException>(action)).Message, StringComparison.Ordinal);
}
