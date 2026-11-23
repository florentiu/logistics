using System.Text.RegularExpressions;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Shipping;

/// <summary>
/// O expediere: coletele unei comenzi trimise printr-un transportator. Se naște din planul
/// confirmat („De expediat”), primește AWB-ul și apoi trece prin stări numai pe drumurile
/// permise (<see cref="ShipmentStatusExtensions"/>). Fiecare schimbare dă o expediere nouă.
/// </summary>
/// <remarks>
/// <c>Pending</c> e cererea către transportator încă fără rezultat (<see cref="CarrierRequest"/>):
/// cât există, expedierea nu primește altă cerere și nu-și schimbă starea, în afară de
/// rezultatul cererii. <c>Version</c> e a câta salvare e (0: nesalvată); o salvare peste o
/// versiune veche e refuzată (<see cref="ChangedMeanwhile"/>).
/// </remarks>
public sealed partial record Shipment(
    int? Id,
    string OrderNumber,
    DateOnly PlanDate,
    string CarrierId,
    ShipmentStatus Status,
    string? Awb,
    int Parcels,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? TrackingUrl = null,
    string? ExternalRef = null,
    CarrierRequest? Pending = null,
    int Version = 0)
{
    /// <summary>O expediere nouă, din planul confirmat al zilei date.</summary>
    public static Shipment Ready(string orderNumber, DateOnly planDate, string carrierId, int parcels, DateTimeOffset at) =>
        new(null, orderNumber, planDate, carrierId, ShipmentStatus.Ready, null, parcels, at, at);

    /// <summary>
    /// AWB-ul primit de la transportator (scris de mână, dat de integrare sau găsit la el după o
    /// generare fără răspuns). Încheie cererea de generare, dacă era una.
    /// </summary>
    public Shipment Book(string awb, DateTimeOffset at)
    {
        var code = awb.Trim().ToUpperInvariant();
        if (Status != ShipmentStatus.Ready)
        {
            throw new InvalidTransitionException($"Expedierea e „{Status.Title}”: AWB-ul se pune doar când e „De expediat”.");
        }
        if (!AwbPattern().IsMatch(code))
        {
            throw new InvalidTransitionException("AWB-ul are 4–40 de litere, cifre sau liniuțe.");
        }

        return this with { Status = ShipmentStatus.Booked, Awb = code, UpdatedAt = at, Pending = null };
    }

    /// <summary>
    /// Trece în starea dată, dacă drumul e permis. Înapoi la „De expediat” înseamnă AWB anulat
    /// (și încheie cererea de anulare, dacă era una). Cât o cerere către transportator așteaptă
    /// rezultatul, starea nu se schimbă altfel.
    /// </summary>
    public Shipment MoveTo(ShipmentStatus to, DateTimeOffset at)
    {
        if (to == ShipmentStatus.Booked)
        {
            throw new InvalidTransitionException("„AWB generat” se pune odată cu AWB-ul.");
        }
        if (Pending is { } pending && !(pending.Kind == CarrierRequestKind.Cancel && to == ShipmentStatus.Ready))
        {
            throw Waiting(pending);
        }
        if (!Status.CanMoveTo(to))
        {
            throw new InvalidTransitionException($"Din „{Status.Title}” nu se poate trece în „{to.Title}”.");
        }

        return to == ShipmentStatus.Ready
            ? this with { Status = to, Awb = null, UpdatedAt = at, TrackingUrl = null, ExternalRef = null, Pending = null } // AWB anulat: și legătura lui
            : this with { Status = to, UpdatedAt = at };
    }

    /// <summary>Ce a mai dat transportatorul odată cu AWB-ul: pagina de urmărire și referința lui.</summary>
    public Shipment Linked(string? trackingUrl, string? externalRef) => this with { TrackingUrl = trackingUrl, ExternalRef = externalRef };

    /// <summary>Planul s-a schimbat înainte de AWB: alt transportator sau alte colete.</summary>
    public Shipment Replan(string carrierId, int parcels, DateTimeOffset at)
    {
        if (Status != ShipmentStatus.Ready)
        {
            throw new InvalidTransitionException("Cu AWB generat, transportatorul nu se mai schimbă din plan.");
        }
        if (Pending is { } pending)
        {
            throw Waiting(pending);
        }

        return this with { CarrierId = carrierId, Parcels = parcels, UpdatedAt = at };
    }

    /// <summary>
    /// I se cere transportatorului să genereze AWB-ul (din „De expediat”) sau să-l anuleze (dintr-o
    /// stare din care se poate anula). Refuzat dacă o altă cerere așteaptă încă rezultatul.
    /// </summary>
    public Shipment Asked(CarrierRequestKind kind, string by, DateTimeOffset at)
    {
        if (Pending is { } pending)
        {
            throw Waiting(pending);
        }
        if (kind == CarrierRequestKind.Book && Status != ShipmentStatus.Ready)
        {
            throw new InvalidTransitionException($"Expedierea e „{Status.Title}”: AWB-ul se generează doar când e „De expediat”.");
        }
        if (kind == CarrierRequestKind.Cancel && (Awb is null || !Status.CanMoveTo(ShipmentStatus.Ready)))
        {
            throw new InvalidTransitionException($"Din „{Status.Title}” AWB-ul nu se mai anulează.");
        }

        return this with { Pending = new CarrierRequest(kind, at, by), UpdatedAt = at };
    }

    /// <summary>Apelul s-a terminat fără un răspuns clar: cererea rămâne, cu rezultatul necunoscut.</summary>
    public Shipment Unanswered(DateTimeOffset at) =>
        Pending is { } pending ? this with { Pending = pending with { Unknown = true }, UpdatedAt = at } : this;

    /// <summary>Cererea s-a încheiat fără efect (transportatorul a refuzat-o sau nu s-a făcut): expedierea rămâne cum era.</summary>
    public Shipment Settled(DateTimeOffset at) => this with { Pending = null, UpdatedAt = at };

    /// <summary>Refuzul unui pas pe expedierea asta, schimbată între timp de altcineva.</summary>
    public ConcurrentChangeException ChangedMeanwhile() =>
        new($"Expedierea comenzii {OrderNumber} s-a schimbat între timp: altcineva a lucrat pe ea. Uită-te din nou pe listă și reia pasul.");

    private static InvalidTransitionException Waiting(CarrierRequest pending) =>
        new($"Se așteaptă rezultatul de la transportator: {pending}. Până atunci expedierea nu se schimbă.");

    /// <summary>AWB: litere, cifre și liniuță, ca la transportatorii din România.</summary>
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9-]{3,39}$")]
    private static partial Regex AwbPattern();
}
