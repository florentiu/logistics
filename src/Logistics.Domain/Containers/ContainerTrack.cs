using Logistics.Domain.Geo;

namespace Logistics.Domain.Containers;

/// <summary>Linia maritimă (armatorul): codul SCAC („MAEU”) și numele.</summary>
public sealed record ShippingLine(string Code, string Name);

/// <summary>
/// Un port: codul UN/LOCODE („ROCND”; gol dacă sursa nu-l dă), numele și unde e pe hartă, dacă
/// îl știe sursa (un port fără loc nu se desenează).
/// </summary>
public sealed record Port(string Code, string Name, Point? Location = null)
{
    /// <summary>Același port: după cod, iar fără cod după nume.</summary>
    public bool IsSameAs(Port? other) =>
        other is not null && (Code.Length > 0 && other.Code.Length > 0
            ? string.Equals(Code, other.Code, StringComparison.OrdinalIgnoreCase)
            : string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>O navă: numele și numărul IMO (7 cifre), dacă îl dă sursa.</summary>
public sealed record Vessel(string Name, string? Imo);

/// <summary>Ce s-a întâmplat cu containerul (vocabularul DCSA Track &amp; Trace, pe care îl folosesc liniile).</summary>
public enum ContainerEventKind
{
    /// <summary>A intrat în terminal (GTIN).</summary>
    GateIn,

    /// <summary>A fost încărcat pe navă (LOAD).</summary>
    Loaded,

    /// <summary>Nava a plecat din port (DEPA).</summary>
    Departed,

    /// <summary>Nava a sosit în port (ARRI).</summary>
    Arrived,

    /// <summary>A fost descărcat de pe navă (DISC).</summary>
    Discharged,

    /// <summary>A ieșit din terminal (GTOT).</summary>
    GateOut,

    /// <summary>Altceva (vamă, golire, inspecție …): se arată cu descrierea sursei.</summary>
    Other,
}

/// <summary>
/// Un eveniment al containerului: când, ce, dacă s-a întâmplat deja (efectiv) sau e doar
/// estimat, unde, cu ce navă și voiaj, și descrierea dată de sursă. Ora e în ora României.
/// </summary>
public sealed record ContainerEvent(
    DateTimeOffset At,
    ContainerEventKind Kind,
    bool Actual,
    Port? Port,
    Vessel? Vessel,
    string? Voyage,
    string Description);

/// <summary>
/// Ce știe o sursă despre un container, în forma aplicației (aceeași pentru orice sursă): linia,
/// portul de încărcare și cel de descărcare (destinația), ETA și ATA la destinație și evenimentele.
/// </summary>
public sealed record ContainerTrack(
    ShippingLine Line,
    Port? Origin,
    Port? Destination,
    DateTimeOffset? Eta,
    DateTimeOffset? Ata,
    IReadOnlyList<ContainerEvent> Events);
