using System.Text.Json.Serialization;
using Logistics.Domain.Containers;
using Logistics.Domain.Geo;

namespace Logistics.Web.Containers;

/// <summary>Un port: codul UN/LOCODE („ROCND”; gol dacă sursa nu-l dă) și numele.</summary>
public sealed record PortEntry(string Code, string Name)
{
    public static PortEntry? From(Port? port) => port is null ? null : new(port.Code, port.Name);
}

/// <summary>
/// Un container: codul, dacă e urmărit, linia, starea (numele și culoarea status-chip), unde e (o frază), nava,
/// drumul, sosirea (estimată sau reală și dacă ETA-ul a trecut fără ca nava să fi ajuns), când s-a întrebat sursa
/// și care, iar dacă datele nu vin, de ce (<c>ProblemTone</c>: „danger” de rezolvat, „warning” o așteptare).
/// </summary>
public sealed record ContainerEntry(
    string Number,
    bool Active,
    ShippingLine? Line,
    string StatusTitle,
    string Tone,
    string Text,
    Vessel? Vessel,
    PortEntry? Origin,
    PortEntry? Destination,
    DateTimeOffset? Eta,
    DateTimeOffset? Ata,
    bool EtaPassed,
    DateTimeOffset? CheckedAt,
    string? SourceName,
    string Problem,
    string ProblemTone)
{
    public static ContainerEntry From(ContainerView view)
    {
        var container = view.Container;
        return new(
            view.Number,
            container.Active,
            container.Line,
            view.StatusTitle,
            view.Tone,
            view.Journey.Text,
            view.Journey.Vessel,
            PortEntry.From(container.Origin),
            PortEntry.From(container.Destination),
            container.Eta,
            container.Ata,
            view.Journey.EtaPassed,
            container.CheckedAt,
            view.SourceName,
            container.Problem,
            view.ProblemTone);
    }
}

/// <summary>Ce s-a întâmplat într-un port: când, ce (pentru oameni), dacă s-a întâmplat sau e estimat, nava și voiajul.</summary>
public sealed record ContainerEventEntry(DateTimeOffset At, string Title, bool Actual, Vessel? Vessel, string? Voyage)
{
    public static ContainerEventEntry From(ContainerEvent item) => new(
        item.At,
        item.Kind == ContainerEventKind.Other ? item.Description : ContainerView.Title(item.Kind),
        item.Actual,
        item.Vessel,
        item.Voyage);
}

/// <summary>Un port de pe drum (null: evenimente fără port) și evenimentele de acolo, în ordine.</summary>
public sealed record ContainerStopEntry(PortEntry? Port, IReadOnlyList<ContainerEventEntry> Events)
{
    public static ContainerStopEntry From(ContainerStop stop) => new(PortEntry.From(stop.Port), [.. stop.Events.Select(ContainerEventEntry.From)]);
}

/// <summary>Un container, cu drumul pe porturi.</summary>
public sealed record ContainerResponse(ContainerEntry Container, IReadOnlyList<ContainerStopEntry> Stops)
{
    public static ContainerResponse From(ContainerView view) => new(ContainerEntry.From(view), [.. view.Journey.Stops.Select(ContainerStopEntry.From)]);
}

/// <summary>O pagină din containere (cele urmărite întâi, apoi după ETA) și câte sunt urmărite, din toate.</summary>
public sealed record ContainersResponse(IReadOnlyList<ContainerEntry> Containers, int Active, int Page, int PerPage, int Total);

/// <summary>
/// O sursă: cheia, numele, locul în ordine (null: nefolosită), limita lunară (null: fără), dacă are cheie API
/// (niciodată cheia) și câte containere noi a luat luna asta.
/// </summary>
public sealed record SourceEntry(string Source, string Name, int? Position, int? MonthlyLimit, bool HasKey, int TakenThisMonth)
{
    public static SourceEntry From(SourceState state) =>
        new(state.Source.Key, state.Source.Name, state.Position, state.MonthlyLimit, state.HasKey, state.TakenThisMonth);
}

/// <summary>Sursele și dacă cine cere le poate schimba (administratorul).</summary>
public sealed record SourcesResponse(IReadOnlyList<SourceEntry> Sources, bool CanEdit);

/// <summary>Un punct pe hartă.</summary>
public sealed record MapPoint(double Lat, double Lng)
{
    public static MapPoint From(Point point) => new(point.Lat, point.Lng);
}

/// <summary>Bucata de drum pe mare a unui container: cea parcursă sau cea rămasă până la destinație.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SeaRouteKind>))]
public enum SeaRouteKind
{
    [JsonStringEnumMemberName("traveled")]
    Traveled,

    [JsonStringEnumMemberName("remaining")]
    Remaining,
}

/// <summary>Drumul pe mare al unui container, punct cu punct.</summary>
public sealed record MapRoute(string Number, SeaRouteKind Kind, IReadOnlyList<MapPoint> Line);

/// <summary>Unde e un container acum, cu ce arată fereastra lui; <c>AtSea</c>: locul e estimat pe drum.</summary>
public sealed record MapContainer(
    string Number,
    string StatusTitle,
    string Tone,
    string Text,
    string? Vessel,
    string? Origin,
    string? Destination,
    DateTimeOffset? Eta,
    bool EtaPassed,
    bool AtSea,
    MapPoint Position);

/// <summary>Un port de pe drumurile containerelor; <c>Destination</c>: e destinația cel puțin unuia.</summary>
public sealed record MapPort(string Code, string Name, bool Destination, MapPoint Location);

/// <summary>
/// Harta containerelor urmărite care n-au ieșit din port: drumurile lor pe mare (parcurs și rămas), unde e
/// fiecare acum și porturile drumurilor.
/// </summary>
public sealed record ContainersMapResponse(IReadOnlyList<MapRoute> Routes, IReadOnlyList<MapContainer> Containers, IReadOnlyList<MapPort> Ports)
{
    public static ContainersMapResponse Of(IEnumerable<ContainerView> views, ISeaRoutes routes, DateTimeOffset now)
    {
        List<MapRoute> lines = [];
        List<MapContainer> containers = [];
        var ports = new OrderedDictionary<string, (Port Port, bool Destination)>();
        foreach (var view in views.Where(view => view.Container is { Active: true, DeliveredAt: null }))
        {
            var trace = ContainerTrace.Of(view.Container, view.Journey, routes, now);
            if (trace.Position is not { } position)
            {
                continue;
            }
            foreach (var (line, kind) in new[] { (trace.Traveled, SeaRouteKind.Traveled), (trace.Remaining, SeaRouteKind.Remaining) }.Where(pair => pair.Item1.Count > 1))
            {
                lines.Add(new MapRoute(view.Number, kind, [.. line.Select(MapPoint.From)]));
            }
            var container = view.Container;
            containers.Add(new MapContainer(
                view.Number,
                view.StatusTitle,
                view.Tone,
                view.Journey.Text,
                view.Journey.Vessel?.Name,
                container.Origin?.Name,
                container.Destination?.Name,
                container.Eta,
                view.Journey.EtaPassed,
                trace.AtSea,
                MapPoint.From(position)));
            foreach (var port in trace.Places)
            {
                var key = port.Code.Length > 0 ? port.Code : port.Name;
                var destination = port.IsSameAs(container.Destination) || (ports.TryGetValue(key, out var seen) && seen.Destination);
                ports[key] = (port, destination);
            }
        }

        return new(lines, containers, [.. ports.Values.Select(place => new MapPort(place.Port.Code, place.Port.Name, place.Destination, MapPoint.From(place.Port.Location!)))]);
    }
}
