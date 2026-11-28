using Logistics.Domain.Labels;

namespace Logistics.Web.Labels;

/// <summary>Coletele din planul de azi, pe transport: întâi cursele dubelor, apoi fiecare transportator și ce e neplanificat.</summary>
public sealed record ParcelGroupsResponse(IReadOnlyList<ParcelGroup> Groups);

/// <summary>
/// Transportul de pe foaie: cu ce pleacă (cheia: „flota”, un transportator …; null: nu se știe), cum scrie, mașina, capătul cursei,
/// oprirea (din câte), dacă pleacă cu flota (oprirea și UIT-ul) sau cu un transportator (AWB-ul), dacă partida cere
/// UIT, UIT-ul și AWB-ul scrise de mână.
/// </summary>
public sealed record SheetTransport(
    string? Method,
    string Label,
    string? Plate,
    string? Destination,
    int? Stop,
    int? Stops,
    bool IsFleet,
    bool IsCourier,
    bool UitRequired,
    string Uit,
    string Awb)
{
    public static SheetTransport From(TransportBlock block) => new(
        block.Transport.Key,
        block.Label,
        block.Plate,
        block.Destination,
        block.Stop,
        block.Stops,
        block.IsFleet,
        block.IsCourier,
        block.UitRequired,
        block.Uit,
        block.Awb);
}

/// <summary>
/// Foaia din tiplă a unui colet: codul, al câtelea e din câte, adresa din codul QR (pagina coletului) și codul QR
/// (SVG), comanda și când a intrat, ziua livrării, destinatarul, expeditorul, transportul, observațiile, câmpurile
/// corectate de mână și conținutul.
/// </summary>
public sealed record ParcelSheet(
    string Code,
    int N,
    int Total,
    string Link,
    string Qr,
    string Order,
    DateTimeOffset Received,
    DateOnly Date,
    Recipient Recipient,
    Sender Sender,
    SheetTransport Transport,
    string Notes,
    IReadOnlyList<string> Edited,
    Content Content)
{
    public static ParcelSheet From(ParcelLabel label) => new(
        label.Code,
        label.N,
        label.Total,
        label.Link,
        label.Qr,
        label.Order,
        label.Received,
        label.Date,
        label.Recipient,
        label.Sender,
        SheetTransport.From(label.Transport),
        label.Notes,
        label.Edited,
        label.Content);
}

/// <summary>Foile de tipărit: ce scrie deasupra lor (comanda, cursa sau coletul), ziua livrării și foile, în ordine.</summary>
public sealed record ParcelSheetsResponse(string Title, DateOnly Date, IReadOnlyList<ParcelSheet> Sheets);
