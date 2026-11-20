using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tms.History;
using Tms.Orders;
using Tms.Planning;
using Tms.Settings;
using Tms.Shared;
using Tms.Shipping.Gateway;
using Tms.Transport;

namespace Tms.Shipping;

/// <summary>
/// Expedierile: se nasc din planul confirmat (ca observator al planificării), primesc AWB-ul
/// (scris de mână sau de la integrarea transportatorului) și își schimbă starea doar pe
/// drumurile permise: de mână sau de la transportator (webhook, urmărire). Fiecare pas intră
/// în pașii expedierii și în istoricul firmei (cine, când).
/// </summary>
public sealed class ShippingService(
    IShipmentRepository shipments,
    HistoryLog history,
    TimeProvider clock,
    Gateways gateways,
    IOrderRepository orders,
    SettingsStore settings) : IPlanObserver
{
    /// <summary>
    /// Planul zilei s-a confirmat: câte o expediere „De expediat” pentru fiecare comandă trimisă
    /// printr-un transportator. Se poate confirma de mai multe ori: o comandă nu primește a doua
    /// expediere, iar una fără AWB urmează planul (alt transportator, sau anulată dacă a trecut
    /// pe flotă / neplanificată).
    /// </summary>
    public async Task ConfirmedAsync(DayPlan day, CancellationToken cancellationToken = default)
    {
        var now = clock.GetLocalNow();
        var existing = await shipments.ActiveForAsync([.. day.Plan.Orders.Select(o => o.Order.Number)], cancellationToken).ConfigureAwait(false);
        var created = 0;

        foreach (var planned in day.Plan.Orders)
        {
            var shipment = existing.GetValueOrDefault(planned.Order.Number);
            var carrier = planned.Is(Method.Curierat) ? planned.Carrier : null;
            var unbooked = shipment is { Status: ShipmentStatus.Ready }; // fără AWB: urmează planul

            if (carrier is not null && shipment is null)
            {
                var saved = await shipments.SaveAsync(Shipment.Ready(planned.Order.Number, day.Date, carrier.Id, planned.Order.Parcels, now), cancellationToken).ConfigureAwait(false);
                await EventAsync(saved, "Din planul confirmat", ShipmentEventSource.Plan, cancellationToken).ConfigureAwait(false);
                created++;
            }
            else if (carrier is not null && unbooked && (shipment!.CarrierId != carrier.Id || shipment.Parcels != planned.Order.Parcels))
            {
                var saved = await shipments.SaveAsync(shipment.Replan(carrier.Id, planned.Order.Parcels, now), cancellationToken).ConfigureAwait(false);
                await EventAsync(saved, $"Planul s-a schimbat: {carrier.Name}", ShipmentEventSource.Plan, cancellationToken).ConfigureAwait(false);
            }
            else if (carrier is null && unbooked)
            {
                var saved = await shipments.SaveAsync(shipment!.MoveTo(ShipmentStatus.Cancelled, now), cancellationToken).ConfigureAwait(false);
                await EventAsync(saved, "Nu mai pleacă prin curierat", ShipmentEventSource.Plan, cancellationToken).ConfigureAwait(false);
            }
        }

        if (created > 0)
        {
            await history.RecordAsync(HistoryAction.ShipmentsCreated, Day(day.Date), new JsonObject { ["count"] = created }, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Transportatorul expedierii are integrare (AWB, etichetă și stări prin API)?</summary>
    public async Task<bool> IsAutomaticAsync(Shipment shipment, CancellationToken cancellationToken = default) =>
        gateways.IsAutomatic(await CarrierOfAsync(shipment, cancellationToken).ConfigureAwait(false));

    /// <summary>AWB-ul unei expedieri „De expediat”, scris de mână.</summary>
    public async Task<Shipment> BookAsync(int id, string awb, CancellationToken cancellationToken = default)
    {
        var shipment = await GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (await IsAutomaticAsync(shipment, cancellationToken).ConfigureAwait(false))
        {
            var carrier = await CarrierOfAsync(shipment, cancellationToken).ConfigureAwait(false);
            throw new InvalidTransitionException($"La {carrier.Name}, AWB-ul îl generează integrarea: „Generează AWB”.");
        }

        var booked = shipment.Book(awb, clock.GetLocalNow());

        return await BookedAsync(booked, $"AWB {booked.Awb}", ShipmentEventSource.Manual, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>AWB-ul generat de integrarea transportatorului (Innoship …), cu pagina de urmărire.</summary>
    public async Task<Shipment> GenerateAsync(int id, CancellationToken cancellationToken = default)
    {
        var shipment = await GetAsync(id, cancellationToken).ConfigureAwait(false);
        var carrier = await CarrierOfAsync(shipment, cancellationToken).ConfigureAwait(false);
        var gateway = await GatewayOfAsync(shipment, cancellationToken).ConfigureAwait(false);
        if (shipment.Status != ShipmentStatus.Ready)
        {
            throw new InvalidTransitionException($"Expedierea e „{shipment.Status.Title}”: AWB-ul se generează doar când e „De expediat”.");
        }

        var booking = await gateway.BookAsync(await RequestForAsync(shipment, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        var booked = shipment.Book(booking.Awb, clock.GetLocalNow()).Linked(booking.TrackingUrl, booking.ExternalRef);

        return await BookedAsync(booked, $"AWB {booked.Awb} generat de {carrier.Name}", ShipmentEventSource.Carrier, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Eticheta de lipit pe colet (PDF), de la integrarea transportatorului.</summary>
    public async Task<LabelFile> LabelAsync(int id, CancellationToken cancellationToken = default)
    {
        var shipment = await GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (shipment.Awb is null)
        {
            throw new InvalidTransitionException("Expedierea nu are AWB încă.");
        }

        return await (await GatewayOfAsync(shipment, cancellationToken).ConfigureAwait(false)).LabelAsync(shipment, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Altă stare, dacă drumul e permis (altfel <see cref="InvalidTransitionException"/>). AWB
    /// anulat (înapoi la „De expediat”) se anulează întâi și la transportator, dacă are integrare.
    /// </summary>
    public async Task<Shipment> ChangeStatusAsync(
        int id,
        ShipmentStatus to,
        string note = "",
        ShipmentEventSource source = ShipmentEventSource.Manual,
        CancellationToken cancellationToken = default)
    {
        var before = await GetAsync(id, cancellationToken).ConfigureAwait(false);
        var after = before.MoveTo(to, clock.GetLocalNow()); // întâi verificarea, apoi transportatorul
        if (to == ShipmentStatus.Ready && source == ShipmentEventSource.Manual && await IsAutomaticAsync(before, cancellationToken).ConfigureAwait(false))
        {
            await (await GatewayOfAsync(before, cancellationToken).ConfigureAwait(false)).CancelAsync(before, cancellationToken).ConfigureAwait(false);
        }

        var saved = await shipments.SaveAsync(after, cancellationToken).ConfigureAwait(false);
        var text = Texts.Left(Texts.Trim(note), 200);
        await EventAsync(saved, text, source, cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.ShipmentStatus, saved.OrderNumber, new JsonObject
        {
            ["from"] = before.Status.Title,
            ["to"] = to.Title,
            ["note"] = text,
        }, cancellationToken).ConfigureAwait(false);

        return saved;
    }

    /// <summary>
    /// Întreabă transportatorii cu integrare unde au ajuns expedierile pe drum și aplică ce s-a
    /// schimbat (verificarea periodică).
    /// </summary>
    /// <returns>Câte expedieri și-au schimbat starea.</returns>
    public async Task<int> TrackAsync(CancellationToken cancellationToken = default)
    {
        var byCarrier = new OrderedDictionary<string, List<Shipment>>();
        foreach (var shipment in await shipments.InProgressAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!byCarrier.TryGetValue(shipment.CarrierId, out var list))
            {
                byCarrier[shipment.CarrierId] = list = [];
            }
            list.Add(shipment);
        }

        var carriers = await CarriersAsync(cancellationToken).ConfigureAwait(false);
        var changed = 0;
        foreach (var (carrierId, list) in byCarrier)
        {
            if (await gateways.ForAsync(carriers.Get(carrierId), cancellationToken).ConfigureAwait(false) is { } gateway)
            {
                changed += await ApplyAsync(await gateway.TrackAsync(list, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
            }
        }

        return changed;
    }

    /// <summary>
    /// Stările venite de la transportator (urmărire sau webhook). Ce nu e o schimbare sau nu e un
    /// drum permis (de exemplu o stare veche, venită târziu) se lasă deoparte.
    /// </summary>
    /// <returns>Câte expedieri și-au schimbat starea.</returns>
    public async Task<int> ApplyAsync(IEnumerable<TrackingUpdate> updates, CancellationToken cancellationToken = default)
    {
        var changed = 0;
        foreach (var update in updates)
        {
            var shipment = await shipments.FindByAwbAsync(update.Awb, cancellationToken).ConfigureAwait(false);
            // „AWB generat” vine doar odată cu AWB-ul; o stare veche, venită târziu, nu e un drum permis
            if (shipment is not { Id: { } id } || update.Status == ShipmentStatus.Booked || !shipment.Status.CanMoveTo(update.Status))
            {
                continue;
            }
            await ChangeStatusAsync(id, update.Status, update.Note, ShipmentEventSource.Carrier, cancellationToken).ConfigureAwait(false);
            changed++;
        }

        return changed;
    }

    /// <summary>Stare → câte expedieri, pentru fiecare stare (în ordinea stărilor).</summary>
    public async Task<IReadOnlyDictionary<ShipmentStatus, int>> CountsAsync(CancellationToken cancellationToken = default)
    {
        var counts = await shipments.CountsAsync(cancellationToken).ConfigureAwait(false);

        return new OrderedDictionary<ShipmentStatus, int>(Enum.GetValues<ShipmentStatus>().Select(s => KeyValuePair.Create(s, counts.GetValueOrDefault(s))));
    }

    public Task<IReadOnlyList<ShipmentEvent>> EventsAsync(int id, CancellationToken cancellationToken = default) =>
        shipments.EventsAsync(id, cancellationToken);

    /// <summary>Ce primește transportatorul: destinatarul din comandă, coletele ei și expeditorul din Setări.</summary>
    private async Task<ShipmentRequest> RequestForAsync(Shipment shipment, CancellationToken cancellationToken)
    {
        var order = await orders.FindAsync(shipment.OrderNumber, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidTransitionException($"Comanda {shipment.OrderNumber} nu mai există.");
        if (order.Phone is null)
        {
            throw new InvalidTransitionException($"Comanda {order.Number} nu are telefon de contact, iar curierul îl cere. Vine din ERP odată cu comanda.");
        }
        var current = await settings.LoadAsync(cancellationToken).ConfigureAwait(false);
        var company = current.Company;
        static string Street(string? street, string? number) => Texts.Trim($"{street} {number}");
        var firstLine = order.Lines.Items().FirstOrDefault().Field("name");

        return new ShipmentRequest(
            Shipment: shipment,
            From: new Address(company.Name, company.Name, Street(company.Street, company.Number), current.Depot.Name, current.Depot.County, company.PostalCode),
            To: new Address(order.Client, order.Client, Street(order.Street, order.StreetNo), order.City, order.County, order.PostalCode ?? "", order.Phone, order.Email ?? ""),
            Parcels: order.Packages,
            Contents: firstLine.ValueKind == JsonValueKind.String ? firstLine.GetString()! : "Colete");
    }

    private async Task<Shipment> BookedAsync(Shipment booked, string note, ShipmentEventSource source, CancellationToken cancellationToken)
    {
        var saved = await shipments.SaveAsync(booked, cancellationToken).ConfigureAwait(false);
        await EventAsync(saved, note, source, cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.ShipmentBooked, saved.OrderNumber, new JsonObject
        {
            ["carrier"] = (await CarrierOfAsync(saved, cancellationToken).ConfigureAwait(false)).Name,
            ["awb"] = saved.Awb,
        }, cancellationToken).ConfigureAwait(false);

        return saved;
    }

    private async Task<ICarrierGateway> GatewayOfAsync(Shipment shipment, CancellationToken cancellationToken)
    {
        var carrier = await CarrierOfAsync(shipment, cancellationToken).ConfigureAwait(false);

        return await gateways.ForAsync(carrier, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidTransitionException($"{carrier.Name} nu are integrare: AWB-ul se scrie de mână.");
    }

    private async Task<Carrier> CarrierOfAsync(Shipment shipment, CancellationToken cancellationToken) =>
        (await CarriersAsync(cancellationToken).ConfigureAwait(false)).Get(shipment.CarrierId);

    private async Task<Carriers> CarriersAsync(CancellationToken cancellationToken) =>
        (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Rules.Carriers;

    private async Task<Shipment> GetAsync(int id, CancellationToken cancellationToken) =>
        await shipments.FindAsync(id, cancellationToken).ConfigureAwait(false)
        ?? throw new InvalidTransitionException("Expedierea nu există.");

    private Task EventAsync(Shipment shipment, string note, ShipmentEventSource source, CancellationToken cancellationToken) =>
        shipments.AddEventAsync(
            shipment.Id ?? throw new InvalidOperationException("O expediere salvată are id."),
            new ShipmentEvent(shipment.UpdatedAt, shipment.Status, note, source),
            cancellationToken);

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
