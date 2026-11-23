using System.Globalization;
using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Domain.Shipping.Gateway;

namespace Logistics.Domain.Shipping;

/// <summary>
/// Expedierile: se nasc din planul confirmat (ca observator al planificării), primesc AWB-ul
/// (scris de mână sau de la integrarea transportatorului) și își schimbă starea doar pe
/// drumurile permise: de mână sau de la transportator (webhook, urmărire). Fiecare pas intră
/// în pașii expedierii și în istoricul firmei (cine, când).
/// </summary>
/// <remarks>
/// <para>Fiecare pas care scrie e o unitate de lucru (<see cref="IUnitOfWork"/>).</para>
/// <para>
/// Generarea și anularea AWB-ului la un transportator cu integrare au trei pași: cererea se
/// notează pe expediere (<see cref="CarrierRequest"/>, un al doilea clic o găsește și e
/// refuzat); transportatorul se întreabă în afara oricărei tranzacții și până la capăt (o
/// pagină închisă nu mai oprește apelul); rezultatul se salvează. La un refuz clar, cererea se
/// șterge, cu motivul în pașii expedierii. Fără un răspuns clar
/// (<see cref="UncertainGatewayException"/>), sau dacă aplicația cade între apel și salvare,
/// cererea rămâne, iar omul o lămurește după ce verifică la transportator
/// (<see cref="ResolveAsync"/>). Așa nu apare niciodată, fără să se vadă, un AWB al doilea sau
/// unul pierdut.
/// </para>
/// </remarks>
public sealed class ShippingService(
    IShipmentRepository shipments,
    IUnitOfWork unitOfWork,
    HistoryLog history,
    TimeProvider clock,
    ICurrentUser user,
    Gateways gateways,
    IOrderRepository orders,
    SettingsStore settings) : IPlanObserver
{
    /// <summary>Câte caractere are cel mult nota scrisă de om la o schimbare de stare.</summary>
    public const int NoteMaxLength = 200;

    /// <summary>
    /// Planul zilei s-a confirmat: câte o expediere „De expediat” pentru fiecare comandă trimisă
    /// printr-un transportator. Se poate confirma de mai multe ori: o comandă nu primește a doua
    /// expediere, iar una fără AWB urmează planul (alt transportator, sau anulată dacă a trecut
    /// pe flotă / neplanificată). Una cu AWB cerut la transportator rămâne cum e.
    /// </summary>
    public Task ConfirmedAsync(DayPlan day, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var now = clock.GetLocalNow();
                var existing = await shipments.ActiveForAsync([.. day.Plan.Orders.Select(o => o.Order.Number)], cancellationToken).ConfigureAwait(false);
                var created = 0;

                foreach (var planned in day.Plan.Orders)
                {
                    var shipment = existing.GetValueOrDefault(planned.Order.Number);
                    var carrier = planned.Is(Method.Curierat) ? planned.Carrier : null;
                    var unbooked = shipment is { Status: ShipmentStatus.Ready, Pending: null }; // fără AWB (nici cerut): urmează planul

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

                return created;
            },
            cancellationToken);

    /// <summary>Transportatorul expedierii are integrare (AWB, etichetă și stări prin API)?</summary>
    public async Task<bool> IsAutomaticAsync(Shipment shipment, CancellationToken cancellationToken = default) =>
        gateways.IsAutomatic(await CarrierOfAsync(shipment, cancellationToken).ConfigureAwait(false));

    /// <summary>AWB-ul unei expedieri „De expediat”, scris de mână.</summary>
    public Task<Shipment> BookAsync(int id, string awb, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var shipment = await GetAsync(id, cancellationToken).ConfigureAwait(false);
                if (await IsAutomaticAsync(shipment, cancellationToken).ConfigureAwait(false))
                {
                    var carrier = await CarrierOfAsync(shipment, cancellationToken).ConfigureAwait(false);
                    throw new InvalidTransitionException($"La {carrier.Name}, AWB-ul îl generează integrarea: „Generează AWB”.");
                }

                var booked = shipment.Book(awb, clock.GetLocalNow());

                return await BookedAsync(booked, $"AWB {booked.Awb}", ShipmentEventSource.Manual, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);

    /// <summary>
    /// AWB-ul generat de integrarea transportatorului (Innoship …), cu pagina de urmărire. Vezi
    /// pașii (cerere, apel, rezultat) în descrierea clasei.
    /// </summary>
    /// <exception cref="UncertainGatewayException">
    /// Transportatorul n-a dat un răspuns clar: expedierea rămâne cu generarea cerută, de lămurit.
    /// </exception>
    public async Task<Shipment> GenerateAsync(int id, CancellationToken cancellationToken = default)
    {
        // 1. cererea, notată pe expediere: un al doilea clic o găsește și e refuzat
        var (asked, carrier, gateway, request) = await unitOfWork.RunAsync(
            async () =>
            {
                var shipment = await GetAsync(id, cancellationToken).ConfigureAwait(false);
                var carrier = await CarrierOfAsync(shipment, cancellationToken).ConfigureAwait(false);
                var gateway = await GatewayOfAsync(shipment, cancellationToken).ConfigureAwait(false);
                var request = await RequestForAsync(shipment, cancellationToken).ConfigureAwait(false); // ce lipsește (telefonul), înainte de cerere
                var asked = await shipments.SaveAsync(shipment.Asked(CarrierRequestKind.Book, user.Actor.Name, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);

                return (asked, carrier, gateway, request with { Shipment = asked });
            },
            cancellationToken).ConfigureAwait(false);

        // 2. transportatorul, în afara tranzacției și până la capăt
        Booking booking;
        try
        {
            booking = await gateway.BookAsync(request, CancellationToken.None).ConfigureAwait(false);
        }
        catch (UncertainGatewayException exception)
        {
            throw await UnansweredAsync(asked, exception, "Nu se știe dacă AWB-ul s-a generat").ConfigureAwait(false);
        }
        catch (GatewayException exception)
        {
            await RefusedAsync(asked, exception).ConfigureAwait(false);
            throw;
        }

        // 3. rezultatul: orice s-ar întâmpla la salvare, omul află AWB-ul
        try
        {
            return await unitOfWork.RunAsync(
                () => BookedAsync(
                    asked.Book(booking.Awb, clock.GetLocalNow()).Linked(booking.TrackingUrl, booking.ExternalRef),
                    $"AWB {booking.Awb} generat de {carrier.Name}",
                    ShipmentEventSource.Carrier,
                    CancellationToken.None),
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            throw NotSaved($"{carrier.Name} a generat AWB-ul {booking.Awb}", "cu AWB-ul acesta", exception);
        }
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
    /// anulat de mână (înapoi la „De expediat”) la un transportator cu integrare se anulează
    /// întâi la el, în trei pași, ca la generare.
    /// </summary>
    /// <exception cref="UncertainGatewayException">
    /// Transportatorul n-a dat un răspuns clar la anulare: expedierea rămâne cu anularea cerută, de lămurit.
    /// </exception>
    public async Task<Shipment> ChangeStatusAsync(
        int id,
        ShipmentStatus to,
        string note = "",
        ShipmentEventSource source = ShipmentEventSource.Manual,
        CancellationToken cancellationToken = default)
    {
        if (source == ShipmentEventSource.Manual && note.Trim().Length > NoteMaxLength)
        {
            throw new InvalidTransitionException($"Nota are cel mult {NoteMaxLength} de caractere.");
        }
        if (to == ShipmentStatus.Ready && source == ShipmentEventSource.Manual
            && await IsAutomaticAsync(await GetAsync(id, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false))
        {
            return await CancelAtCarrierAsync(id, note, cancellationToken).ConfigureAwait(false);
        }

        return await unitOfWork.RunAsync(
            async () => await StatusAsync(await GetAsync(id, cancellationToken).ConfigureAwait(false), to, note, source, cancellationToken).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Lămurește o cerere către transportator rămasă fără rezultat, după ce omul a verificat la
    /// transportator: s-a făcut (la generare, cu AWB-ul găsit acolo) sau nu. Doar după ce
    /// rezultatul nu mai poate veni de la sine (<see cref="CarrierRequest.IsUnanswered"/>), ca să
    /// nu se suprapună cu un răspuns pe drum.
    /// </summary>
    /// <param name="id">Expedierea.</param>
    /// <param name="done">S-a făcut la transportator (AWB-ul s-a generat sau s-a anulat)?</param>
    /// <param name="awb">La o generare făcută: AWB-ul găsit la transportator.</param>
    /// <param name="cancellationToken">Oprește pasul.</param>
    public Task<Shipment> ResolveAsync(int id, bool done, string? awb = null, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var shipment = await GetAsync(id, cancellationToken).ConfigureAwait(false);
                var now = clock.GetLocalNow();
                var pending = shipment.Pending ?? throw new InvalidTransitionException("Expedierea nu așteaptă niciun rezultat de la transportator.");
                if (!pending.IsUnanswered(now))
                {
                    throw new InvalidTransitionException(
                        string.Create(CultureInfo.InvariantCulture, $"Rezultatul încă poate veni ({pending}). Lămurește-o dacă nu apare în {CarrierRequest.AnswerTime.TotalMinutes:0} minute."));
                }
                if (pending.Kind == CarrierRequestKind.Book && done && string.IsNullOrWhiteSpace(awb))
                {
                    throw new InvalidTransitionException("Scrie AWB-ul găsit la transportator.");
                }

                var (after, answer) = (pending.Kind, done) switch
                {
                    (CarrierRequestKind.Book, true) => (shipment.Book(awb!, now), "s-a generat"),
                    (CarrierRequestKind.Cancel, true) => (shipment.MoveTo(ShipmentStatus.Ready, now), "s-a anulat"),
                    (CarrierRequestKind.Book, false) => (shipment.Settled(now), "nu s-a generat"),
                    _ => (shipment.Settled(now), "nu s-a anulat"),
                };
                if (after.Awb is { } code && pending.Kind == CarrierRequestKind.Book)
                {
                    answer += $", AWB {code}";
                }
                var carrier = (await CarrierOfAsync(shipment, cancellationToken).ConfigureAwait(false)).Name;
                var saved = await shipments.SaveAsync(after, cancellationToken).ConfigureAwait(false);
                await EventAsync(saved, $"{pending.Title} la {carrier}, lămurită: {answer}", ShipmentEventSource.Manual, cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.ShipmentAnswered, saved.OrderNumber, new JsonObject
                {
                    ["request"] = pending.Title,
                    ["carrier"] = carrier,
                    ["answer"] = answer,
                }, cancellationToken).ConfigureAwait(false);

                return saved;
            },
            cancellationToken);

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
            // „AWB generat” vine doar odată cu AWB-ul; o stare veche, venită târziu, nu e un drum permis;
            // cât o anulare cerută așteaptă rezultatul, starea nu se schimbă (o aduce urmărirea de după)
            if (shipment is not { Id: { } id } || shipment.Pending is not null || update.Status == ShipmentStatus.Booked || !shipment.Status.CanMoveTo(update.Status))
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
        static string Street(string? street, string? number) => $"{street} {number}".Trim();

        return new ShipmentRequest(
            Shipment: shipment,
            From: new Address(company.Name, company.Name, Street(company.Street, company.Number), current.Depot.Name, current.Depot.County, company.PostalCode),
            To: new Address(order.Client, order.Client, Street(order.Street, order.StreetNo), order.City, order.County, order.PostalCode ?? "", order.Phone, order.Email ?? ""),
            Parcels: order.Packages,
            Contents: (order.Lines.Count > 0 ? order.Lines[0].Name : null) ?? "Colete");
    }

    /// <summary>AWB-ul anulat la transportator, apoi la noi: cerere, apel, rezultat (ca la generare).</summary>
    private async Task<Shipment> CancelAtCarrierAsync(int id, string note, CancellationToken cancellationToken)
    {
        var (asked, carrier, gateway) = await unitOfWork.RunAsync(
            async () =>
            {
                var shipment = await GetAsync(id, cancellationToken).ConfigureAwait(false);
                var now = clock.GetLocalNow();
                _ = shipment.MoveTo(ShipmentStatus.Ready, now); // întâi verificarea drumului, apoi transportatorul
                var carrier = await CarrierOfAsync(shipment, cancellationToken).ConfigureAwait(false);
                var gateway = await GatewayOfAsync(shipment, cancellationToken).ConfigureAwait(false);
                var asked = await shipments.SaveAsync(shipment.Asked(CarrierRequestKind.Cancel, user.Actor.Name, now), cancellationToken).ConfigureAwait(false);

                return (asked, carrier, gateway);
            },
            cancellationToken).ConfigureAwait(false);

        try
        {
            await gateway.CancelAsync(asked, CancellationToken.None).ConfigureAwait(false);
        }
        catch (UncertainGatewayException exception)
        {
            throw await UnansweredAsync(asked, exception, "Nu se știe dacă AWB-ul s-a anulat").ConfigureAwait(false);
        }
        catch (GatewayException exception)
        {
            await RefusedAsync(asked, exception).ConfigureAwait(false);
            throw;
        }

        try
        {
            return await unitOfWork.RunAsync(
                () => StatusAsync(asked, ShipmentStatus.Ready, note, ShipmentEventSource.Manual, CancellationToken.None),
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            throw NotSaved($"{carrier.Name} a anulat AWB-ul {asked.Awb}", "cu „s-a anulat”", exception);
        }
    }

    /// <summary>Starea nouă, salvată, cu pasul expedierii și istoricul.</summary>
    private async Task<Shipment> StatusAsync(Shipment before, ShipmentStatus to, string note, ShipmentEventSource source, CancellationToken cancellationToken)
    {
        var saved = await shipments.SaveAsync(before.MoveTo(to, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
        var text = note.Trim();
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
    /// Transportatorul n-a dat un răspuns clar: cererea rămâne pe expediere, de lămurit, cu motivul
    /// în pașii ei. Dă excepția pentru om (ce s-a întâmplat și ce are de făcut).
    /// </summary>
    private async Task<UncertainGatewayException> UnansweredAsync(Shipment asked, UncertainGatewayException exception, string unknown)
    {
        var message = $"{exception.Message} {unknown}: verifică la transportator, apoi lămurește expedierea.";
        await unitOfWork.RunAsync(
            async () =>
            {
                var saved = await shipments.SaveAsync(asked.Unanswered(clock.GetLocalNow()), CancellationToken.None).ConfigureAwait(false);
                await EventAsync(saved, message, ShipmentEventSource.Carrier, CancellationToken.None).ConfigureAwait(false);

                return saved;
            },
            CancellationToken.None).ConfigureAwait(false);

        return new UncertainGatewayException(message, exception);
    }

    /// <summary>Transportatorul a refuzat clar: cererea se șterge, expedierea rămâne cum era, cu motivul în pașii ei.</summary>
    private Task<Shipment> RefusedAsync(Shipment asked, GatewayException exception) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var saved = await shipments.SaveAsync(asked.Settled(clock.GetLocalNow()), CancellationToken.None).ConfigureAwait(false);
                await EventAsync(saved, exception.Message, ShipmentEventSource.Carrier, CancellationToken.None).ConfigureAwait(false);

                return saved;
            },
            CancellationToken.None);

    /// <summary>
    /// Transportatorul a făcut ce i s-a cerut, dar la noi nu s-a putut salva: cererea rămâne pe
    /// expediere, iar omul află ce a făcut transportatorul, ca s-o lămurească.
    /// </summary>
    private static GatewayException NotSaved(string done, string how, Exception exception)
    {
        var why = exception is DomainException or ConcurrentChangeException ? $" ({exception.Message.TrimEnd('.')})" : "";

        return new GatewayException($"{done}, dar nu s-a putut salva{why}. Expedierea rămâne cu cererea în așteptare: lămurește-o {how}.", exception);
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
