namespace Logistics.Domain.Containers;

/// <summary>
/// Un container urmărit: codul, cine l-a pus și când, sursa care îl urmărește (și de când, ca să
/// se numere în limita ei lunară) și ce a spus ultima dată: linia, porturile, ETA și ATA la
/// destinație, problema (dacă sursa nu a dat date) și de când are rost să fie întrebată din nou.
/// Evenimentele stau separat (<see cref="IContainerRepository.EventsAsync"/>).
/// </summary>
public sealed record TrackedContainer
{
    public int? Id { get; init; }

    public required ContainerNumber Number { get; init; }

    public DateTimeOffset AddedAt { get; init; }

    public required string AddedBy { get; init; }

    /// <summary>Urmărit; false după ce omul l-a oprit.</summary>
    public bool Active { get; init; } = true;

    /// <summary>Cheia sursei care îl urmărește (<see cref="IContainerSource.Key"/>), sau null până îl găsește una.</summary>
    public string? Source { get; init; }

    /// <summary>De când e la <see cref="Source"/>: din luna asta se numără în limita sursei.</summary>
    public DateTimeOffset? SourceSince { get; init; }

    public ShippingLine? Line { get; init; }

    /// <summary>Portul de încărcare.</summary>
    public Port? Origin { get; init; }

    /// <summary>Portul de descărcare (destinația).</summary>
    public Port? Destination { get; init; }

    /// <summary>Sosirea estimată la destinație.</summary>
    public DateTimeOffset? Eta { get; init; }

    /// <summary>Sosirea efectivă la destinație.</summary>
    public DateTimeOffset? Ata { get; init; }

    /// <summary>Când a ieșit din terminalul de destinație: drumul s-a încheiat și nu mai e întrebat.</summary>
    public DateTimeOffset? DeliveredAt { get; init; }

    /// <summary>Cum a răspuns sursa ultima dată; null până la prima întrebare.</summary>
    public SourceResult? LastResult { get; init; }

    /// <summary>De ce nu sunt date noi (mesajul sursei); gol când ultima întrebare a adus date.</summary>
    public string Problem { get; init; } = "";

    public DateTimeOffset? CheckedAt { get; init; }

    /// <summary>Nu se întreabă înainte de ora asta (sursa nu are date noi sau a cerut o pauză).</summary>
    public DateTimeOffset? AskAgainAt { get; init; }

    public int Version { get; init; }

    public static TrackedContainer New(ContainerNumber number, string addedBy, DateTimeOffset at) =>
        new() { Number = number, AddedBy = addedBy, AddedAt = at };

    /// <summary>Se întreabă din nou: e urmărit, drumul nu s-a încheiat, iar sursa nu a cerut să aștepte.</summary>
    public bool IsDue(DateTimeOffset now) => Active && DeliveredAt is null && (AskAgainAt is null || AskAgainAt <= now);

    /// <summary>După răspunsul sursei date (null: niciuna nu l-a luat): datele noi, sau doar problema.</summary>
    public TrackedContainer Answered(SourceAnswer answer, string? source, DateTimeOffset now)
    {
        var moved = source is not null && source != Source;
        var next = this with
        {
            Source = source ?? Source,
            SourceSince = moved ? now : SourceSince,
            LastResult = answer.Result,
            Problem = answer.Result == SourceResult.Found ? "" : answer.Message,
            CheckedAt = now,
            AskAgainAt = answer.AskAgainAt,
        };

        return answer.Track is { } track
            ? next with
            {
                Line = track.Line,
                Origin = track.Origin,
                Destination = track.Destination,
                Eta = track.Eta,
                Ata = track.Ata,
                DeliveredAt = track.Events
                    .Where(e => e.Actual && e.Kind == ContainerEventKind.GateOut && e.Port?.IsSameAs(track.Destination) == true)
                    .Select(e => (DateTimeOffset?)e.At)
                    .Max(),
            }
            : next;
    }
}
