namespace Logistics.Domain.Containers;

/// <summary>Unde e containerul pe drum, după ultimul eveniment efectiv.</summary>
public enum ContainerStatus
{
    /// <summary>Niciun eveniment efectiv încă.</summary>
    Unknown,

    /// <summary>În portul de plecare, încă neîncărcat sau încărcat pe navă.</summary>
    AtOrigin,

    /// <summary>Pe navă, pe mare sau într-un port de escală.</summary>
    AtSea,

    /// <summary>Descărcat într-un port de transbordare (sau încărcat acolo pe altă navă).</summary>
    Transshipment,

    /// <summary>Nava a sosit la destinație.</summary>
    Arrived,

    /// <summary>Descărcat la destinație.</summary>
    Discharged,

    /// <summary>A ieșit din terminalul de destinație: drumul s-a încheiat.</summary>
    Delivered,
}

/// <summary>Un port de pe drum, cu evenimentele de acolo (efective și estimate), în ordinea orelor.</summary>
public sealed record ContainerStop(Port? Port, IReadOnlyList<ContainerEvent> Events);

/// <summary>
/// Drumul containerului, calculat doar din forma aplicației (<see cref="TrackedContainer"/> și
/// evenimentele lui), deci la fel oricare a fost sursa: unde e (starea și o frază), nava, porturile
/// pe rând și dacă ETA-ul a trecut fără ca nava să fi ajuns.
/// </summary>
public sealed record ContainerJourney(ContainerStatus Status, string Text, Vessel? Vessel, IReadOnlyList<ContainerStop> Stops, bool EtaPassed)
{
    public static ContainerJourney Of(TrackedContainer container, IReadOnlyList<ContainerEvent> events, DateTimeOffset now)
    {
        var ordered = events.OrderBy(e => e.At).ToList();
        var actual = ordered.Where(e => e.Actual && e.Kind != ContainerEventKind.Other).ToList();
        var last = actual.LastOrDefault();
        var departed = actual.Any(e => e.Kind == ContainerEventKind.Departed);
        var atDestination = last?.Port?.IsSameAs(container.Destination) == true;
        var status = last?.Kind switch
        {
            null => ContainerStatus.Unknown,
            ContainerEventKind.GateOut when atDestination => ContainerStatus.Delivered,
            ContainerEventKind.Discharged when atDestination => ContainerStatus.Discharged,
            ContainerEventKind.Arrived when atDestination => ContainerStatus.Arrived,
            ContainerEventKind.Departed or ContainerEventKind.Arrived => ContainerStatus.AtSea,
            ContainerEventKind.Discharged => ContainerStatus.Transshipment,
            _ => departed ? ContainerStatus.Transshipment : ContainerStatus.AtOrigin,
        };
        // nava pe care e acum: de la încărcare până la descărcare
        var vessel = last is not null && OnBoard(last.Kind) ? actual.LastOrDefault(e => OnBoard(e.Kind) && e.Vessel is not null)?.Vessel : null;
        var arrived = container.Ata is not null || status is ContainerStatus.Arrived or ContainerStatus.Discharged or ContainerStatus.Delivered;

        return new ContainerJourney(
            status,
            last is null ? (ordered.Count == 0 ? "Fără evenimente încă" : "Programat, încă neplecat") : Sentence(last),
            vessel,
            StopsOf(ordered),
            container.Eta < now && !arrived);
    }

    private static bool OnBoard(ContainerEventKind kind) => kind is ContainerEventKind.Loaded or ContainerEventKind.Departed or ContainerEventKind.Arrived;

    private static string Sentence(ContainerEvent last)
    {
        var port = last.Port?.Name ?? "port necunoscut";
        var vessel = last.Vessel?.Name;

        return last.Kind switch
        {
            ContainerEventKind.GateIn => $"Intrat în terminal, {port}",
            ContainerEventKind.Loaded => vessel is null ? $"Încărcat pe navă, {port}" : $"Încărcat pe {vessel}, {port}",
            ContainerEventKind.Departed => vessel is null ? $"Pe mare, plecat din {port}" : $"Pe mare cu {vessel}, plecat din {port}",
            ContainerEventKind.Arrived => vessel is null ? $"Nava a sosit în {port}" : $"{vessel} a sosit în {port}",
            ContainerEventKind.Discharged => $"Descărcat în {port}",
            _ => $"Ieșit din terminal, {port}",
        };
    }

    // evenimentele la rând, în același port, fac o oprire
    private static List<ContainerStop> StopsOf(List<ContainerEvent> ordered)
    {
        List<ContainerStop> stops = [];
        List<ContainerEvent> here = [];
        foreach (var item in ordered)
        {
            if (here.Count > 0 && !SamePlace(here[0].Port, item.Port))
            {
                stops.Add(new ContainerStop(here[0].Port, here));
                here = [];
            }
            here.Add(item);
        }
        if (here.Count > 0)
        {
            stops.Add(new ContainerStop(here[0].Port, here));
        }

        return stops;
    }

    private static bool SamePlace(Port? a, Port? b) => a is null ? b is null : a.IsSameAs(b);
}
