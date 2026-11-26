using Logistics.Domain.Containers;

namespace Logistics.Web.Containers;

/// <summary>
/// Un container cum îl arată paginile și API-ul: ce știe aplicația despre el, drumul calculat din
/// evenimente (<see cref="ContainerJourney"/>) și numele sursei.
/// </summary>
public sealed record ContainerView(TrackedContainer Container, ContainerJourney Journey, IReadOnlyList<ContainerEvent> Events, string? SourceName)
{
    public static ContainerView Of(TrackedContainer container, IReadOnlyList<ContainerEvent> events, IReadOnlyList<IContainerSource> sources, DateTimeOffset now) => new(
        container,
        ContainerJourney.Of(container, events, now),
        events,
        container.Source is { } key ? sources.FirstOrDefault(source => source.Key == key)?.Name ?? key : null);

    public string Number => Container.Number.Value;

    /// <summary>Numele stării, pentru oameni.</summary>
    public string StatusTitle => Title(Journey.Status);

    /// <summary>Culoarea stării (status-chip is-…): pe drum, ajuns; fără culoare până pleacă.</summary>
    public string Tone => Journey.Status switch
    {
        ContainerStatus.AtSea or ContainerStatus.Transshipment => "accent",
        ContainerStatus.Arrived or ContainerStatus.Discharged or ContainerStatus.Delivered => "success",
        _ => "",
    };

    /// <summary>De ce nu sunt date noi: o problemă de rezolvat (cheie, cotă, negăsit) sau doar o așteptare.</summary>
    public string ProblemTone => Container.LastResult is SourceResult.Pending or SourceResult.Unavailable ? "warning" : "danger";

    public static string Title(ContainerStatus status) => status switch
    {
        ContainerStatus.AtOrigin => "La plecare",
        ContainerStatus.AtSea => "Pe mare",
        ContainerStatus.Transshipment => "Transbordare",
        ContainerStatus.Arrived => "Sosit",
        ContainerStatus.Discharged => "Descărcat",
        ContainerStatus.Delivered => "Ieșit din port",
        _ => "Fără evenimente",
    };

    /// <summary>Ce s-a întâmplat, pe scurt, pentru oameni.</summary>
    public static string Title(ContainerEventKind kind) => kind switch
    {
        ContainerEventKind.GateIn => "Intrat în terminal",
        ContainerEventKind.Loaded => "Încărcat pe navă",
        ContainerEventKind.Departed => "Nava a plecat",
        ContainerEventKind.Arrived => "Nava a sosit",
        ContainerEventKind.Discharged => "Descărcat",
        ContainerEventKind.GateOut => "Ieșit din terminal",
        _ => "Altele",
    };
}
