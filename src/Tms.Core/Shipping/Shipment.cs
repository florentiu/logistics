using System.Text.RegularExpressions;
using Tms.Shared;

namespace Tms.Shipping;

/// <summary>
/// O expediere: coletele unei comenzi trimise printr-un transportator. Se naște din planul
/// confirmat („De expediat”), primește AWB-ul și apoi trece prin stări numai pe drumurile
/// permise (<see cref="ShipmentStatusExtensions"/>). Fiecare schimbare dă o expediere nouă.
/// </summary>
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
    string? ExternalRef = null)
{
    /// <summary>O expediere nouă, din planul confirmat al zilei date.</summary>
    public static Shipment Ready(string orderNumber, DateOnly planDate, string carrierId, int parcels, DateTimeOffset at) =>
        new(null, orderNumber, planDate, carrierId, ShipmentStatus.Ready, null, parcels, at, at);

    /// <summary>AWB-ul primit de la transportator (scris de mână sau dat de integrare).</summary>
    public Shipment Book(string awb, DateTimeOffset at)
    {
        var code = Texts.UpperAscii(Texts.Trim(awb));
        if (Status != ShipmentStatus.Ready)
        {
            throw new InvalidTransitionException($"Expedierea e „{Status.Title}”: AWB-ul se pune doar când e „De expediat”.");
        }
        if (!AwbPattern().IsMatch(code))
        {
            throw new InvalidTransitionException("AWB-ul are 4–40 de litere, cifre sau liniuțe.");
        }

        return this with { Status = ShipmentStatus.Booked, Awb = code, UpdatedAt = at };
    }

    /// <summary>Trece în starea dată, dacă drumul e permis. Înapoi la „De expediat” înseamnă AWB anulat.</summary>
    public Shipment MoveTo(ShipmentStatus to, DateTimeOffset at)
    {
        if (to == ShipmentStatus.Booked)
        {
            throw new InvalidTransitionException("„AWB generat” se pune odată cu AWB-ul.");
        }
        if (!Status.CanMoveTo(to))
        {
            throw new InvalidTransitionException($"Din „{Status.Title}” nu se poate trece în „{to.Title}”.");
        }

        return to == ShipmentStatus.Ready
            ? this with { Status = to, Awb = null, UpdatedAt = at, TrackingUrl = null, ExternalRef = null } // AWB anulat: și legătura lui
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

        return this with { CarrierId = carrierId, Parcels = parcels, UpdatedAt = at };
    }

    /// <summary>AWB: litere, cifre și liniuță, ca la transportatorii din România.</summary>
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9-]{3,39}$")]
    private static partial Regex AwbPattern();
}
